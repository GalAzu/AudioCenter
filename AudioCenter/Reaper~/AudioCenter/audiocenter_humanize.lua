-- @noindex
-- The Humanize window: small random changes for selected items, numbered variations and scattered copies.
local R = reaper
return function(folder)
local M = dofile(folder .. "audiocenter_core.lua")
local I = dofile(folder .. "audiocenter_items.lua")(M)
R.set_action_options(1 | 4)

local COLORS = {
  back = { 0.16, 0.16, 0.17 }, card = { 0.22, 0.22, 0.23 }, line = { 1, 1, 1, 0.07 }, text = { 0.88, 0.88, 0.88 },
  dim = { 0.62, 0.62, 0.64 }, accent = { 1, 0.49, 0.36 }, warn = { 0.96, 0.76, 0.35 }, dark = { 0.12, 0.07, 0.05 },
}
-- key, label, most, how it reads, what it does
local SLIDERS = {
  { "volume",  "Volume",       12,  "± %.1f dB", "Louder or quieter by up to this much." },
  { "pitch",   "Pitch",        12,  "± %.1f st", "Higher or lower by up to this many semitones." },
  { "time",    "Timing",       200, "± %.0f ms", "Earlier or later. In copies it moves the parts of a sound against each other." },
  { "pan",     "Left / right", 100, "± %.0f %%", "To the left or right of where it is now." },
  { "start",   "Start later",  100, "0 to %.0f ms", "Skips a little of the beginning, which softens or changes the attack." },
  { "shorten", "Shorten",      80,  "0 to %.0f %%", "Cuts the end and fades it." },
  { "reverse", "Reverse",      100, "%.0f %% of them", "How many play backwards." },
}
local CHECKS = {
  { "middle", "Large changes are rare", "Most results stay close to the original. Off: every amount is as likely." },
  { "tape", "Pitch also changes speed", "Like tape. Higher is shorter. Off: the length stays." },
  { "together", "Move overlapping items together", "Items that overlap are one sound and get the same change." },
  { "takes", "Pick a random take", "For items with several takes." },
}
local ROW, WIDTH, HEIGHT = 28, 400, 516

local s = { volume = 2.5, pitch = 1, time = 15, pan = 10, start = 0, shorten = 0, reverse = 0, middle = true, tape = true, together = true, takes = false }
for key, default in pairs(s) do
  local saved = R.GetExtState(M.EXT, "humanize_" .. key)
  if saved ~= "" then
    if type(default) == "boolean" then s[key] = saved == "1" else s[key] = tonumber(saved) or default end
  end
end
local function save()
  for key, value in pairs(s) do
    R.SetExtState(M.EXT, "humanize_" .. key, type(value) == "boolean" and (value and "1" or "0") or string.format("%.3f", value), true)
  end
end

local scale, dragging, message, hint = 1, nil, "", nil
local memory, memory_proj = {}, nil
local mouse = { down = false, hit = false, double = false, right = false, last = 0, last_x = 0, last_y = 0 }

local function color(c, alpha) gfx.set(c[1], c[2], c[3], alpha or c[4] or 1) end
local function box(x, y, w, h, c, alpha) color(c, alpha) gfx.rect(x * scale, y * scale, w * scale, h * scale, true) end
local function inside(x, y, w, h)
  local mx, my = gfx.mouse_x / scale, gfx.mouse_y / scale
  return mx >= x and mx < x + w and my >= y and my < y + h
end
local function text(label, x, y, w, h, c, flags, font)
  gfx.setfont(font or 1)
  color(c)
  gfx.x, gfx.y = x * scale, y * scale
  gfx.drawstr(label, (flags or 0) | 4, (x + w) * scale, (y + h) * scale)
end
local function button(label, x, y, w, h, main, off)
  local over = inside(x, y, w, h) and not off and not dragging
  box(x, y, w, h, main and COLORS.accent or COLORS.card, off and 0.4 or 1)
  if over then box(x, y, w, h, { 1, 1, 1 }, 0.1) end
  text(label, x, y, w, h, off and COLORS.dim or main and COLORS.dark or COLORS.text, 1, main and 2 or 1)
  return over and mouse.hit
end

-- The slider moves finely near zero, where most of the useful amounts are.
local function slider(row, y, w)
  local key, label, most, format = row[1], row[2], row[3], row[4]
  local x, width = 124, w - 124 - 110
  if inside(12, y, w - 24, ROW) then
    if not dragging then hint = row[5] .. " Double-click to type, right-click for none." end
    if mouse.right then s[key] = 0 save()
    elseif mouse.double then
      mouse.hit = false
      local ok, typed = R.GetUserInputs(label, 1, "Up to,extrawidth=40", string.format("%g", s[key]))
      if ok and tonumber(typed) then s[key] = math.max(0, math.min(most, math.abs(tonumber(typed)))) save() end
    elseif mouse.hit and inside(x - 8, y, width + 16, ROW) then dragging = key end
  end
  if dragging == key then
    local t = math.max(0, math.min(1, (gfx.mouse_x / scale - x) / width))
    s[key] = most * t * t
  end
  local t = math.sqrt(s[key] / most)
  text(label, 12, y, 108, ROW, s[key] > 0 and COLORS.text or COLORS.dim)
  box(x, y + ROW / 2 - 2, width, 4, COLORS.card)
  box(x, y + ROW / 2 - 2, width * t, 4, COLORS.accent)
  box(x + width * t - 4, y + ROW / 2 - 7, 8, 14, dragging == key and COLORS.accent or COLORS.text)
  text(s[key] > 0 and string.format(format, s[key]) or "none", w - 102, y, 90, ROW, s[key] > 0 and COLORS.text or COLORS.dim, 2)
end

local function check(row, y, w)
  local over = inside(12, y, w - 24, 24)
  if over then hint = row[3] end
  if over and mouse.hit then s[row[1]] = not s[row[1]] save() end
  box(12, y + 5, 14, 14, COLORS.card)
  if over then box(12, y + 5, 14, 14, { 1, 1, 1 }, 0.1) end
  if s[row[1]] then box(15, y + 8, 8, 8, COLORS.accent) end
  text(row[2], 34, y, w - 46, 24, COLORS.text)
end

-- ---------------------------------------------------------------- what the buttons do

local function humanize(proj, list)
  if I.edit("humanize", function() I.humanize(proj, list, s, memory) end) then
    message = #list .. (#list == 1 and " item changed." or " items changed.") .. " Press again for another try."
  end
end

local function put_back(proj, list)
  local n = 0
  I.edit("put items back", function() n = I.put_back(proj, memory, list) end)
  message = n == 0 and "Nothing to put back. Use Undo for older changes." or n .. (n == 1 and " item" or " items") .. " as before"
end

local function variations(proj, list)
  local ok, values = R.GetUserInputs("Make variations", 2, "Name,How many in total,extrawidth=140", I.name_of(proj, list) .. ",5")
  if not ok then return end
  local name, total = values:match("^%s*(.-)%s*,%s*(%d+)%s*$")
  total = tonumber(total)
  if not total or name == "" or total < 2 or total > 64 then return M.say("Type a name and a number from 2 to 64.") end
  if I.edit("make variations", function() I.variations(proj, list, s, name, total) end) then
    message = (total - 1) .. " added at the end of the session"
  end
end

local function scatter(proj, list)
  local from, to = R.GetSet_LoopTimeRange2(proj, false, false, 0, 0, false)
  local length = to > from and to - from or 30
  local ok, values = R.GetUserInputs("Scatter", 3, "Region name,How many sounds,Over how many seconds,extrawidth=140",
    string.format("amb_%s,%d,%g", I.name_of(proj, list), math.max(2, math.floor(length / 2)), math.floor(length * 100 + 0.5) / 100))
  if not ok then return end
  local name, count, seconds = values:match("^%s*(.-)%s*,%s*(%d+)%s*,%s*([%d%.]+)%s*$")
  count, seconds = tonumber(count), tonumber(seconds)
  if not count or not seconds or name == "" or count < 1 or count > 1000 or seconds <= 0 then
    return M.say("Type a name, up to 1000 sounds and a length in seconds.")
  end
  if I.edit("scatter", function() I.scatter(proj, list, s, name, count, seconds) end) then
    message = count .. " sounds scattered at the end of the session"
  end
end

-- ---------------------------------------------------------------- window

local function setting(key, default) return tonumber(R.GetExtState(M.EXT, key)) or default end
local mine = tostring(R.time_precise())
R.SetExtState(M.EXT, "humanize_window", mine, false) -- The newest window closes an older one.
gfx.ext_retina = 1
gfx.init("Audio Center: Humanize", WIDTH, HEIGHT, 0, setting("humanize_x", 240), setting("humanize_y", 160))

R.atexit(function()
  R.set_action_options(8)
  local _, x, y = gfx.dock(-1, 0, 0, 0, 0)
  R.SetExtState(M.EXT, "humanize_x", tostring(math.floor(x)), true)
  R.SetExtState(M.EXT, "humanize_y", tostring(math.floor(y)), true)
  gfx.quit()
end)

local function frame()
  local key = gfx.getchar()
  if key < 0 or key == 27 or R.GetExtState(M.EXT, "humanize_window") ~= mine then return end
  scale = gfx.ext_retina > 1 and gfx.ext_retina or 1
  local face = R.GetOS():match("^Win") and "Segoe UI" or "Helvetica Neue"
  gfx.setfont(1, face, math.floor(13 * scale + 0.5))
  gfx.setfont(2, face, math.floor(14 * scale + 0.5), string.byte("b"))

  local left, right, now = gfx.mouse_cap & 1 == 1, gfx.mouse_cap & 2 == 2, R.time_precise()
  mouse.hit = left and not mouse.down
  mouse.right = right and not mouse.was_right
  mouse.double = mouse.hit and now - mouse.last < 0.35 and math.abs(gfx.mouse_y - mouse.last_y) < 6 * scale and math.abs(gfx.mouse_x - mouse.last_x) < 6 * scale
  if mouse.hit then mouse.last, mouse.last_x, mouse.last_y = now, gfx.mouse_x, gfx.mouse_y end
  mouse.down, mouse.was_right = left, right
  if dragging and not left then dragging = nil save() end

  local proj = M.project()
  if proj ~= memory_proj then memory, memory_proj = {}, proj end
  local count = R.CountSelectedMediaItems(proj)
  local w = gfx.w / scale
  hint = nil
  box(0, 0, w, gfx.h / scale, COLORS.back)

  local width = (w - 24 - 24) / #I.PRESETS
  for i, preset in ipairs(I.PRESETS) do
    if button(preset[1], 12 + (i - 1) * (width + 8), 12, width, 26) then
      for k, v in pairs(preset[2]) do s[k] = v end
      save()
    end
  end
  local y = 48
  for _, row in ipairs(SLIDERS) do slider(row, y, w) y = y + ROW end
  y = y + 6
  box(12, y, w - 24, 1, COLORS.line)
  y = y + 6
  for _, row in ipairs(CHECKS) do check(row, y, w) y = y + 24 end
  y = y + 6
  box(12, y, w - 24, 1, COLORS.line)
  y = y + 10

  local off, half = count == 0, (w - 24 - 8) / 2
  local go = (key == 13 or key == 32 and gfx.mouse_cap & 8 == 8) and not off
  if button("Humanize", 12, y, half, 32, true, off) or go then humanize(proj, I.selected(proj)) end
  if button("Put back", 20 + half, y, half, 32, false, off) then put_back(proj, I.selected(proj)) end
  y = y + 40
  if inside(12, y, half, 32) then hint = "Adds changed copies in numbered regions. Unity turns them into one sound." end
  if button("Make variations", 12, y, half, 32, false, off) then variations(proj, I.selected(proj)) end
  if inside(20 + half, y, half, 32) then hint = "Fills a stretch of time with changed copies, such as birds, drips or debris." end
  if button("Scatter", 20 + half, y, half, 32, false, off) then scatter(proj, I.selected(proj)) end
  y = y + 42
  gfx.setfont(1)
  color(off and not hint and COLORS.warn or COLORS.dim)
  -- Two lines, broken at a space.
  local words = hint or (off and "Select items in REAPER first." or message ~= "" and message or count .. (count == 1 and " item selected" or " items selected"))
  local line, lines = "", {}
  for word in words:gmatch("%S+") do
    local longer = line == "" and word or line .. " " .. word
    if line ~= "" and gfx.measurestr(longer) > (w - 24) * scale then lines[#lines + 1] = line line = word else line = longer end
  end
  lines[#lines + 1] = line
  for i, l in ipairs(lines) do gfx.x, gfx.y = 12 * scale, (y + (i - 1) * 17) * scale gfx.drawstr(l) end

  if key == 32 and gfx.mouse_cap & 8 == 0 then R.Main_OnCommand(40044, 0) end -- Space plays and stops, as in REAPER.
  if key == 26 then R.Main_OnCommand(40029, 0) end -- Ctrl or Cmd Z
  gfx.update()
  R.defer(frame)
end
frame()
end
