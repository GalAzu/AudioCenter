-- @description Audio Center: send sounds and music to Unity
-- @version 0.4.0
-- @author Gal Azulay
-- @link GitHub https://github.com/GalAzu/AudioCenter
-- @about
--   Regions become sounds and music in Unity, with levels, variations, layers, loops and exit cues.
--   Needs the free Audio Center package in the Unity project. Works on plain REAPER.
--   After installing, run "Audio Center - Listen for Unity" once.
-- @changelog
--   Humanize window, splitting, trimming, loops, loudness, spacing and renaming. Layered sounds.
-- @provides
--   [main] Audio Center - *.lua
--   [nomain] audiocenter_core.lua
--   [nomain] audiocenter_items.lua
--   [nomain] audiocenter_humanize.lua
local folder = debug.getinfo(1, "S").source:match("@(.*[/\\])")
local M = dofile(folder .. "audiocenter_core.lua")
local R = reaper

R.set_action_options(1 | 4)

local COLORS = {
  back = { 0.16, 0.16, 0.17 }, card = { 0.22, 0.22, 0.23 }, line = { 1, 1, 1, 0.07 }, text = { 0.88, 0.88, 0.88 },
  dim = { 0.62, 0.62, 0.64 }, accent = { 1, 0.49, 0.36 }, cool = { 0.43, 0.76, 0.82 }, good = { 0.48, 0.8, 0.52 },
  warn = { 0.96, 0.76, 0.35 }, dark = { 0.12, 0.07, 0.05 },
}
local KIND = { effects = { 0.93, 0.46, 0.33 }, ui = { 0.68, 0.53, 0.82 }, voice = { 0.91, 0.72, 0.31 },
  ambience = { 0.46, 0.69, 0.42 }, music = { 0.36, 0.66, 0.72 } }
local ROW, TOP, BOTTOM = 24, 46, 76

local scale, scroll = 1, 0
local picked, anchor = {}, nil
local mouse = { down = false, hit = false, double = false, right = false, last = 0, last_y = 0 }
local view = { rows = {}, proj = nil, change = -1, scan = 1, message = "", progress = nil }

local function color(c, alpha) gfx.set(c[1], c[2], c[3], alpha or c[4] or 1) end
local function box(x, y, w, h, c, alpha) color(c, alpha) gfx.rect(x * scale, y * scale, w * scale, h * scale, true) end
local function inside(x, y, w, h)
  local mx, my = gfx.mouse_x / scale, gfx.mouse_y / scale
  return mx >= x and mx < x + w and my >= y and my < y + h
end
-- flags: 0 left, 1 centred, 2 right. Always centred vertically and cut at the edge.
local function text(s, x, y, w, h, c, flags, font)
  gfx.setfont(font or 1)
  color(c)
  gfx.x, gfx.y = x * scale, y * scale
  gfx.drawstr(s, (flags or 0) | 4, (x + w) * scale, (y + h) * scale)
end
local function button(label, x, y, w, h, main)
  local over = inside(x, y, w, h) and not M.busy
  box(x, y, w, h, main and COLORS.accent or COLORS.card, M.busy and 0.4 or 1)
  if over then box(x, y, w, h, { 1, 1, 1 }, 0.1) end
  text(label, x, y, w, h, main and COLORS.dark or COLORS.text, 1, main and 2 or 1)
  return over and mouse.hit
end

-- ---------------------------------------------------------------- state

local function rescan()
  local proj, path = M.project()
  local change = R.GetProjectStateChangeCount(proj)
  if proj ~= view.proj then picked, anchor, scroll = {}, nil, 0 end
  if proj == view.proj and change == view.change and path == view.path then return end
  local old = {}
  if proj == view.proj then for _, r in ipairs(view.rows) do old[r.guid] = r.status end end
  view.proj, view.path, view.change = proj, path, change
  view.rows = (M.marks(proj))
  view.unity = M.linked(proj)
  view.rules = M.rules(view.unity)
  view.cache = nil
  view.scan = 1
  view.wait = R.time_precise() + 0.6 -- Let an edit finish before reading the session.
  for _, r in ipairs(view.rows) do r.status = old[r.guid] end
end

-- Reads a few regions at a time so the panel never holds REAPER up.
local function keep_scanning()
  if M.busy or view.scan > #view.rows or R.time_precise() < view.wait then return end
  view.cache = view.cache or M.new_cache(view.proj)
  local till = R.time_precise() + 0.008
  while view.rows[view.scan] and R.time_precise() < till do
    local r = view.rows[view.scan]
    r.status = M.status(view.proj, view.unity or "", r, M.fingerprint(view.cache, r, view.rules))
    r.problems = M.problems(view.proj, r, view.rows, view.cache)
    view.scan = view.scan + 1
  end
end

local function callbacks()
  return {
    progress = function(done, total, name) view.progress = { done / total, "Rendering " .. name .. "  " .. (done + 1) .. " of " .. total } end,
    finished = function(sent, errors)
      view.progress = nil
      view.message = #errors > 0 and errors[1] or sent == 0 and "Nothing changed since the last time you sent." or
        sent .. (sent == 1 and " file sent to Unity" or " files sent to Unity")
      view.bad = #errors > 0
      view.change = -1
      if #errors > 1 then R.ShowConsoleMsg("\nAudio Center:\n" .. table.concat(errors, "\n") .. "\n") end
    end
  }
end

local function send_picked()
  local list = {}
  for _, r in ipairs(view.rows) do if picked[r.guid] then list[#list + 1] = r end end
  if #list == 0 then return M.send_action("selected", callbacks()) end
  if view.path == "" then return M.say("Save the session first.") end
  local unity = M.choose_unity(view.proj)
  if not unity then return end
  if R.AnyTrackSolo(view.proj) and not M.ask("A track is soloed, so only that track will be heard in Unity. Send anyway?") then return end
  local c = callbacks()
  M.send(view.proj, view.path, unity, list, c)
end

local function run(name) dofile(folder .. "Audio Center - " .. name .. ".lua") view.change = -1 end

-- ---------------------------------------------------------------- drawing

local function go_to(r, play)
  R.GetSet_LoopTimeRange2(view.proj, true, false, r.start, r.stop, false)
  R.SetEditCurPos(r.start, true, play)
  if play then R.OnPlayButton() end
end

local function header(w)
  local count = 0
  for _, r in ipairs(view.rows) do if r.status ~= "sent" then count = count + 1 end end
  local name = view.unity and view.unity:match("[^/\\]+$") or "No Unity project yet"
  text(name, 12, 6, w - 24, 18, COLORS.text, 0, 2)
  text(view.unity and (count == 0 and "Unity has everything" or count .. " to send") or "Click to choose", 12, 24, w - 24, 16, COLORS.dim)
  if inside(0, 0, w, TOP) and mouse.hit then run("Choose Unity project") end
end

local LABEL = { new = "New", changed = "Changed", sent = "In Unity" }

local function list(w, h)
  local area = h - TOP - BOTTOM
  local most = math.max(0, #view.rows * ROW - area)
  if inside(0, TOP, w, area) and gfx.mouse_wheel ~= 0 then scroll = scroll - gfx.mouse_wheel / 4 end
  gfx.mouse_wheel = 0
  scroll = math.max(0, math.min(most, scroll))
  if #view.rows == 0 then
    text("No regions yet. Select items and press Regions.", 12, TOP + 10, w - 24, 20, COLORS.dim)
  end
  local hover
  for i = math.floor(scroll / ROW) + 1, math.min(#view.rows, math.ceil((scroll + area) / ROW)) do
    local r, y = view.rows[i], TOP + (i - 1) * ROW - scroll
    if picked[r.guid] then box(0, y, w, ROW - 1, COLORS.cool, 0.2) end
    box(0, y + 3, 4, ROW - 7, KIND[r.kind])
    local bad = r.problems and #r.problems > 0
    local over = inside(0, y, w, ROW) and inside(0, TOP, w, area)
    if over then box(0, y, w, ROW - 1, { 1, 1, 1 }, 0.04) hover = r end
    text("▶", 10, y, 20, ROW, over and COLORS.text or COLORS.dim, 1)
    text(r.name == "" and "(no name)" or r.name, 34, y, w - 34 - 150, ROW, COLORS.text)
    text(string.format("%.2f s", r.stop - r.start), w - 150, y, 60, ROW, COLORS.dim, 2)
    text(bad and "Look" or LABEL[r.status] or "…", w - 84, y, 74, ROW,
      bad and COLORS.warn or r.status == "sent" and COLORS.good or COLORS.cool, 2)
    box(0, y + ROW - 1, w, 1, COLORS.line)
    if over and mouse.hit and not M.busy then
      if inside(6, y, 26, ROW) then go_to(r, true)
      elseif mouse.double then go_to(r, false) R.Main_OnCommand(40031, 0)
      else
        local add = gfx.mouse_cap & 4 ~= 0 -- Command on a Mac, Ctrl elsewhere.
        if gfx.mouse_cap & 8 ~= 0 and anchor then
          picked = {}
          for k = math.min(anchor, i), math.max(anchor, i) do if view.rows[k] then picked[view.rows[k].guid] = true end end
        else
          local was = picked[r.guid]
          if not add then picked = {} end
          picked[r.guid] = not (add and was) or nil
          anchor = i
        end
      end
    end
    if over and mouse.right and not M.busy then
      if not picked[r.guid] then picked, anchor = { [r.guid] = true }, i end
      gfx.x, gfx.y = gfx.mouse_x, gfx.mouse_y
      local choice = gfx.showmenu("Send to Unity|Rename|Show in the session")
      if choice == 1 then send_picked()
      elseif choice == 2 then
        local ok, name = R.GetUserInputs("Rename region", 1, "Name,extrawidth=180,separator=|", r.name)
        if ok and name ~= "" then
          R.Undo_BeginBlock()
          M.rename_region(view.proj, r, name)
          R.Undo_EndBlock("Audio Center: rename region", -1)
        end
      elseif choice == 3 then go_to(r, false) R.Main_OnCommand(40031, 0) end
    end
  end
  if most > 0 then
    local size = math.max(20, area * area / (#view.rows * ROW))
    box(w - 4, TOP + (area - size) * scroll / most, 3, size, { 1, 1, 1 }, 0.25)
  end
  return hover
end

local function footer(w, h, hover)
  local y = h - BOTTOM
  box(0, y, w, BOTTOM, COLORS.back)
  box(0, y, w, 1, COLORS.line)
  if view.progress then
    box(12, y + 8, w - 24, 4, COLORS.card)
    box(12, y + 8, (w - 24) * view.progress[1], 4, COLORS.accent)
    text(view.progress[2], 12, y + 14, w - 24, 18, COLORS.dim)
  elseif hover and hover.problems and #hover.problems > 0 then
    text("This region " .. hover.problems[1], 12, y + 6, w - 24, 20, COLORS.warn)
  else
    text(view.message, 12, y + 6, w - 24, 20, view.bad and COLORS.warn or COLORS.dim)
  end
  local any = next(picked) ~= nil
  local bw, by, bh = (w - 24 - 24) / 4, y + 34, 30
  if button(any and "Send picked" or "Send changed", 12, by, bw, bh, true) then
    if any then send_picked() else M.send_action("changed", callbacks()) end
  end
  if button("Regions", 12 + (bw + 8), by, bw, bh) then run("Create regions from selected items") end
  if button("Humanize", 12 + (bw + 8) * 2, by, bw, bh) then M.launch(folder, "Humanize selected items") end
  if button("Tools", 12 + (bw + 8) * 3, by, bw, bh) then
    gfx.x, gfx.y = gfx.mouse_x, gfx.mouse_y
    local names = { "Send all regions to Unity", "Split recording into sounds", "Trim silence of selected items", "Match loudness of selected items",
      "Space items evenly", "Make seamless loop", "Number selected regions as variations", "Rename regions", "Add loop marker at cursor",
      "Add exit cue at cursor", "Check regions", "Set up tracks for game audio", "Choose Unity project" }
    local docked = gfx.dock(-1) & 1 == 1
    local choice = gfx.showmenu(table.concat(names, "|") .. "||" .. (docked and "!" or "") .. "Dock this panel")
    if choice == 1 then M.send_action("all", callbacks())
    elseif names[choice] then run(names[choice])
    elseif choice == #names + 1 then gfx.dock(docked and 0 or 1) end
  end
end

-- ---------------------------------------------------------------- window

local function setting(key, default) return tonumber(R.GetExtState(M.EXT, key)) or default end
gfx.ext_retina = 1
gfx.init("Audio Center", setting("panel_w", 460), setting("panel_h", 420), setting("panel_dock", 0), setting("panel_x", 200), setting("panel_y", 200))

local function fonts()
  scale = gfx.ext_retina > 1 and gfx.ext_retina or 1
  local face = R.GetOS():match("^Win") and "Segoe UI" or "Helvetica Neue"
  gfx.setfont(1, face, math.floor(13 * scale + 0.5))
  gfx.setfont(2, face, math.floor(14 * scale + 0.5), string.byte("b"))
end

R.atexit(function()
  R.set_action_options(8)
  local dock, x, y, w, h = gfx.dock(-1, 0, 0, 0, 0)
  for key, value in pairs({ panel_dock = dock, panel_x = x, panel_y = y, panel_w = w, panel_h = h }) do
    R.SetExtState(M.EXT, key, tostring(math.floor(value)), true)
  end
  gfx.quit()
  if M.on_exit then M.on_exit() end
end)

local function frame()
  if gfx.getchar() < 0 then return end
  fonts()
  local left, right = gfx.mouse_cap & 1 == 1, gfx.mouse_cap & 2 == 2
  local now = R.time_precise()
  mouse.hit = left and not mouse.down
  mouse.right = right and not mouse.was_right
  mouse.double = mouse.hit and now - mouse.last < 0.35 and math.abs(gfx.mouse_y - mouse.last_y) < 6 * scale
  if mouse.hit then mouse.last, mouse.last_y = now, gfx.mouse_y end
  mouse.down, mouse.was_right = left, right
  if not M.busy then rescan() keep_scanning() end
  local w, h = gfx.w / scale, gfx.h / scale
  box(0, 0, w, h, COLORS.back)
  local hover = list(w, h)
  box(0, 0, w, TOP - 1, COLORS.back)
  box(0, TOP - 1, w, 1, COLORS.line)
  header(w)
  footer(w, h, hover)
  gfx.update()
  R.defer(frame)
end
frame()
