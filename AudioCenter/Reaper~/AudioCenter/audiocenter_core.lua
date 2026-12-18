-- Audio Center for REAPER: shared code for every "Audio Center - ..." action.
-- Plain REAPER is enough. No extensions are used.
-- @noindex

local R = reaper
local M = { VERSION = "0.4.0", EXT = "Audio Center" }

-- ---------------------------------------------------------------- small helpers

function M.say(text) R.MB(text, "Audio Center", 0) end

-- A short message beside the mouse that goes away by itself.
function M.tip(text)
  local x, y = R.GetMousePosition()
  R.TrackCtl_SetToolTip(text, x + 12, y + 12, true)
  local till = R.time_precise() + 2.5
  local function clear()
    if R.time_precise() < till then return R.defer(clear) end
    R.TrackCtl_SetToolTip("", 0, 0, true)
  end
  R.defer(clear)
end

function M.ask(text) return R.MB(text, "Audio Center", 4) == 6 end

local function read_all(path)
  local f = io.open(path, "rb")
  if not f then return nil end
  local s = f:read("*a")
  f:close()
  return s
end
M.read_all = read_all

local function write_all(path, text)
  local f, err = io.open(path, "wb")
  if not f then return false, err end
  f:write(text)
  f:close()
  return true
end
M.write_all = write_all

function M.file_size(path)
  local f = io.open(path, "rb")
  if not f then return nil end
  local n = f:seek("end")
  f:close()
  return n
end

local function split(line, sep)
  local out = {}
  for part in (line .. sep):gmatch("(.-)" .. sep) do out[#out + 1] = part end
  return out
end
M.split = split

local function json_text(s)
  s = s:gsub('[%c"\\]', function(c)
    if c == '"' then return '\\"' elseif c == "\\" then return "\\\\" end
    return string.format("\\u%04x", c:byte())
  end)
  return '"' .. s .. '"'
end

local function number_text(n)
  -- A comma locale would break the file, so force a point.
  return (string.format("%.9f", n):gsub(",", "."))
end

function M.json(value)
  local t = type(value)
  if t == "string" then return json_text(value) end
  if t == "number" then return math.type(value) == "integer" and tostring(value) or number_text(value) end
  if t == "boolean" then return tostring(value) end
  local out = {}
  if value[1] ~= nil or next(value) == nil then
    for i = 1, #value do out[i] = M.json(value[i]) end
    return "[" .. table.concat(out, ",") .. "]"
  end
  local keys = {}
  for k in pairs(value) do keys[#keys + 1] = k end
  table.sort(keys)
  for i, k in ipairs(keys) do out[i] = json_text(k) .. ":" .. M.json(value[k]) end
  return "{" .. table.concat(out, ",") .. "}"
end

-- 64-bit FNV-1a over 8 bytes at a time. Only has to notice a change, not resist an attack.
function M.hash(text, h)
  h = h or 0xcbf29ce484222325
  local n, i = #text, 1
  while i + 7 <= n do
    h = (h ~ (string.unpack("<I8", text, i))) * 0x100000001b3
    h = h ~ (h >> 29)
    i = i + 8
  end
  while i <= n do
    h = (h ~ text:byte(i)) * 0x100000001b3
    i = i + 1
  end
  return h ~ (h >> 32)
end

-- ---------------------------------------------------------------- folders

function M.data_dir()
  local dir = R.GetResourcePath() .. "/Data/AudioCenter"
  R.RecursiveCreateDirectory(dir .. "/requests", 0)
  return dir
end

function M.unity_projects()
  local list = {}
  for line in (read_all(M.data_dir() .. "/unity-projects.txt") or ""):gmatch("[^\r\n]+") do
    local p = split(line, "\t")
    if p[1] ~= "" and R.file_exists(p[1] .. "/ProjectSettings/ProjectVersion.txt") then
      list[#list + 1] = { path = p[1], name = p[2] or p[1]:match("[^/\\]+$") }
    end
  end
  return list
end

-- ---------------------------------------------------------------- the link to Unity

function M.project()
  local proj, path = R.EnumProjects(-1)
  return proj, path or ""
end

function M.linked(proj)
  local _, path = R.GetProjExtState(proj, M.EXT, "unity")
  if path ~= "" and R.file_exists(path .. "/ProjectSettings/ProjectVersion.txt") then return path end
end

function M.link(proj, path)
  R.SetProjExtState(proj, M.EXT, "unity", path)
  M.tell_panel()
  R.MarkProjectDirty(proj)
end

-- Returns the Unity project this session sends to. Asks once and remembers it in the session.
function M.choose_unity(proj, always_ask)
  if not always_ask then
    local path = M.linked(proj)
    if path then return path end
  end
  local list = M.unity_projects()
  if #list == 0 then
    M.say("No Unity project is connected yet.\n\nIn Unity, open Tools > Audio Center > Open Audio Center, choose Reaper and press Connect.")
    return nil
  end
  if #list == 1 then
    if not M.ask("Send this session's sounds to the Unity project \"" .. list[1].name .. "\"?\n\n" .. list[1].path) then return nil end
    M.link(proj, list[1].path)
    return list[1].path
  end
  local text = {}
  for i, p in ipairs(list) do text[i] = i .. "   " .. p.name .. "   " .. p.path end
  M.say("Which Unity project does this session belong to?\nType its number in the next window.\n\n" .. table.concat(text, "\n"))
  local ok, value = R.GetUserInputs("Audio Center", 1, "Project number", "1")
  local pick = ok and list[tonumber(value) or 0]
  if not pick then return nil end
  M.link(proj, pick.path)
  return pick.path
end

-- ---------------------------------------------------------------- names and rules

M.KINDS = { "effects", "ui", "voice", "ambience", "music" }

-- Used until Unity has saved its own levels. mode: off, integrated, momentary, shortterm or peak.
M.DEFAULT_RULES = {
  effects  = { mode = "momentary",  target = -16, ceiling = -1, channels = 2 },
  ui       = { mode = "momentary",  target = -20, ceiling = -1, channels = 2 },
  voice    = { mode = "integrated", target = -18, ceiling = -1, channels = 1 },
  ambience = { mode = "integrated", target = -28, ceiling = -1, channels = 2 },
  music    = { mode = "off",        target = -18, ceiling = -1, channels = 2 },
}

function M.rules(unity)
  local rules = {}
  for k, v in pairs(M.DEFAULT_RULES) do rules[k] = v end
  for line in (unity and read_all(unity .. "/Library/AudioCenter/rules.tsv") or ""):gmatch("[^\r\n]+") do
    local p = split(line, "\t")
    if rules[p[1]] and tonumber(p[3]) then
      rules[p[1]] = { mode = p[2], target = tonumber(p[3]), ceiling = tonumber(p[4]) or -1, channels = tonumber(p[5]) or 2 }
    end
  end
  return rules
end

-- The same reading of names that Audio Center uses in Unity.
function M.kind_of(name)
  local n = name:lower()
  local function starts(...) for _, w in ipairs({ ... }) do if n:sub(1, #w) == w then return true end end end
  local function has(...) for _, w in ipairs({ ... }) do if n:find(w, 1, true) then return true end end end
  if starts("mus", "bgm") or has("@", "bpm") then return "music" end
  if starts("ui", "menu") or has("click", "button", "hover") then return "ui" end
  if starts("vo_", "vo ", "voice", "dialog", "line") then return "voice" end
  if starts("amb") or has("ambien", "loop") then return "ambience" end
  return "effects"
end

-- "step_grass_01" and "step_grass (2)" both become "step_grass".
function M.base_name(name)
  local cut = name:gsub("[%s_%-%.]*[%(%[]?%d+[%)%]]?$", "")
  return cut == "" and name or cut
end

-- "mus_battle@drums" becomes "mus_battle" and "drums".
function M.split_layer(name)
  local base, layer = name:match("^(.-)%s*@%s*(.+)$")
  if base and base ~= "" then return base, layer end
  return name, ""
end

-- ---------------------------------------------------------------- regions and markers

local modern = R.GetRegionOrMarker ~= nil and R.GetRegionOrMarkerInfo_Value ~= nil
M.modern = modern

-- Returns regions and markers, both in timeline order.
function M.marks(proj)
  local regions, markers = {}, {}
  if modern then
    for i = 0, R.GetNumRegionsOrMarkers(proj) - 1 do
      local pm = R.GetRegionOrMarker(proj, i, "")
      local function value(key) return R.GetRegionOrMarkerInfo_Value(proj, pm, key) end
      local function text(key) local _, s = R.GetSetRegionOrMarkerInfo_String(proj, pm, key, "", false) return s end
      local mark = { name = text("P_NAME"), guid = text("GUID"), start = value("D_STARTPOS"),
        number = math.floor(value("I_NUMBER")), selected = value("B_UISEL") ~= 0 }
      if value("B_ISREGION") ~= 0 then
        mark.stop = value("D_ENDPOS")
        regions[#regions + 1] = mark
      else markers[#markers + 1] = mark end
    end
  else
    local i = 0
    while true do
      local ok, is_region, start, stop, name, number = R.EnumProjectMarkers3(proj, i)
      if ok == 0 then break end
      local _, guid = R.GetSetProjectInfo_String(proj, "MARKER_GUID:" .. i, "", false)
      local mark = { name = name, guid = guid, start = start, number = number, selected = false }
      if is_region then
        mark.stop = stop
        regions[#regions + 1] = mark
      else markers[#markers + 1] = mark end
      i = i + 1
    end
  end
  local function by_time(a, b)
    if a.start ~= b.start then return a.start < b.start end
    return a.name < b.name
  end
  table.sort(regions, by_time)
  table.sort(markers, by_time)
  for _, r in ipairs(regions) do
    r.base, r.layer = M.split_layer(r.name)
    r.kind = M.kind_of(r.name)
    r.exits = {}
    for _, m in ipairs(markers) do
      if m.start >= r.start - 1e-6 and m.start < r.stop - 1e-6 then
        local n = m.name:lower()
        if n == "loop" then r.loop = m.start - r.start
        elseif n == "exit" then r.exits[#r.exits + 1] = m.start - r.start end
      end
    end
  end
  return regions, markers
end

function M.find_region(proj, guid)
  for _, r in ipairs((M.marks(proj))) do if r.guid == guid then return r end end
end

function M.rename_region(proj, region, name)
  if modern then
    local pm = R.GetRegionOrMarker(proj, -1, region.guid)
    R.GetSetRegionOrMarkerInfo_String(proj, pm, "P_NAME", name, true)
  else
    R.SetProjectMarker2(proj, region.number, true, region.start, region.stop, name)
  end
end

function M.move_region(proj, region, start, stop)
  if modern then
    local pm = R.GetRegionOrMarker(proj, -1, region.guid)
    -- The far edge goes first, so the region never turns inside out on its way.
    local first, second = { "D_ENDPOS", stop }, { "D_STARTPOS", start }
    if start < region.start then first, second = second, first end
    R.SetRegionOrMarkerInfo_Value(proj, pm, first[1], first[2])
    R.SetRegionOrMarkerInfo_Value(proj, pm, second[1], second[2])
  else
    R.SetProjectMarker2(proj, region.number, true, start, stop, region.name)
  end
end

function M.move_marker(proj, marker, at)
  if modern then R.SetRegionOrMarkerInfo_Value(proj, R.GetRegionOrMarker(proj, -1, marker.guid), "D_STARTPOS", at)
  else R.SetProjectMarker2(proj, marker.number, false, at, 0, marker.name) end
end

function M.select_region(proj, region, on)
  if modern then
    R.SetRegionOrMarkerInfo_Value(proj, R.GetRegionOrMarker(proj, -1, region.guid), "B_UISEL", on and 1 or 0)
  end
end

-- Returns the new region's GUID.
function M.add_region(proj, start, stop, name, color)
  local before = {}
  for _, r in ipairs((M.marks(proj))) do before[r.guid] = true end
  R.AddProjectMarker2(proj, true, start, stop, name, -1, color or 0)
  for _, r in ipairs((M.marks(proj))) do if not before[r.guid] then return r.guid end end
end

-- What "selected" means: regions picked in the region manager or ruler, else regions inside the
-- time selection, else the region under the edit cursor.
function M.selected_regions(proj)
  local all, out = (M.marks(proj)), {}
  for _, r in ipairs(all) do if r.selected then out[#out + 1] = r end end
  if #out > 0 then return out end
  local a, b = R.GetSet_LoopTimeRange2(proj, false, false, 0, 0, false)
  if b > a then
    for _, r in ipairs(all) do if r.start >= a - 1e-6 and r.stop <= b + 1e-6 then out[#out + 1] = r end end
    if #out > 0 then return out end
  end
  local cursor = R.GetCursorPosition()
  for _, r in ipairs(all) do if cursor >= r.start - 1e-6 and cursor < r.stop then out[#out + 1] = r end end
  return out
end

-- ---------------------------------------------------------------- tracks

function M.track_name(track)
  local _, name = R.GetSetMediaTrackInfo_String(track, "P_NAME", "", false)
  return name or ""
end

-- True when the track, or anything inside its folder, has an item in the range.
local function has_items(proj, track, start, stop)
  for i = 0, R.CountMediaItems(proj) - 1 do
    local item = R.GetMediaItem(proj, i)
    local at = R.GetMediaItemInfo_Value(item, "D_POSITION")
    if at < stop - 1e-6 and at + R.GetMediaItemInfo_Value(item, "D_LENGTH") > start + 1e-6 then
      local t = R.GetMediaItemTrack(item)
      while t do
        if t == track then return true end
        t = R.GetParentTrack(t)
      end
    end
  end
  return false
end

-- The files one region makes: { name, layer, track }. track is nil for the full mix.
function M.outputs(proj, region)
  if region.layer ~= "" then
    local wanted = region.layer:lower()
    for i = 0, R.CountTracks(proj) - 1 do
      local track = R.GetTrack(proj, i)
      local name = M.track_name(track):lower()
      if name == wanted or name == "@" .. wanted then return { { name = region.name, layer = region.layer, track = track } } end
    end
    local first, second = R.EnumRegionRenderMatrix(proj, region.number, 0), R.EnumRegionRenderMatrix(proj, region.number, 1)
    if first and not second and first ~= R.GetMasterTrack(proj) then
      return { { name = region.name, layer = region.layer, track = first } }
    end
    return nil, "No track is called \"" .. region.layer .. "\" or \"@" .. region.layer .. "\". Name the track or folder that holds this layer."
  end
  -- Tracks called "@drums" or "@tail" become layers of the music or the sound.
  if region.kind ~= "voice" then
    local out = {}
    for i = 0, R.CountTracks(proj) - 1 do
      local track = R.GetTrack(proj, i)
      local layer = M.track_name(track):match("^@%s*(.+)$")
      if layer and has_items(proj, track, region.start, region.stop) then
        out[#out + 1] = { name = region.name .. "@" .. layer, layer = layer, track = track }
      end
    end
    if #out > 0 then return out end
  end
  return { { name = region.name, layer = "" } }
end

-- ---------------------------------------------------------------- what changed

-- Lines that change by looking at the project and not by working on the sound.
local QUIET = {}
for word in ("SEL LASTSEL TRACKHEIGHT SHOWINMIX FLOATPOS FLOAT DOCKED WNDRECT SHOW IGUID GUID TRACKID FXID EGUID " ..
  "BUSCOMP LANEHEIGHT HEIGHT LAYOUTS VIS ACT_SEL REC LANEREC VU PERF POSITION IID YPOS ZOOM PEAKCOL COLOR INQ WAK"):gmatch("%S+") do QUIET[word] = true end

-- A plug-in's state ends with the name of its preset, which REAPER fills in by itself when a session is opened.
local function is_preset_name(line)
  local bits, bytes = 0, {}
  local n = 0
  for c in line:gmatch("[%w+/]") do
    local b = c:byte()
    local v = b >= 97 and b - 71 or b >= 65 and b - 65 or b >= 48 and b + 4 or b == 43 and 62 or 63
    bits, n = bits << 6 | v, n + 6
    if n >= 8 then n = n - 8 bytes[#bytes + 1] = string.char(bits >> n) bits = bits & ((1 << n) - 1) end
  end
  return table.concat(bytes):match("^\0[^\0]*\0....$") ~= nil
end

-- Some plug-ins write their state a little differently every time, for example with a date in it. For those, what counts
-- is the position of their controls. This list is learned, and kept for this computer.
local restless
local function restless_list()
  if not restless then
    restless = {}
    for key in R.GetExtState(M.EXT, "restless"):gmatch("%x+") do restless[key] = true end
  end
  return restless
end

local function plugin_key(line) return string.format("%x", M.hash(line:match('"([^"]*)"') or line)) end

local function add_restless(key)
  if restless_list()[key] then return false end
  restless[key] = true
  local keys = {}
  for k in pairs(restless) do keys[#keys + 1] = k end
  table.sort(keys)
  R.SetExtState(M.EXT, "restless", table.concat(keys, " "), true)
  return true
end

-- The positions of all controls of every plug-in on a track or take, by plug-in ID. Looks inside containers too.
local function read_controls(track, take)
  local out, api, on = {}, take and "TakeFX_" or "TrackFX_", take or track
  local function visit(fx)
    local guid = R[api .. "GetFXGUID"](on, fx)
    if not guid then return end
    local values = {}
    for p = 0, R[api .. "GetNumParams"](on, fx) - 1 do values[p + 1] = string.format("%.5f", R[api .. "GetParamNormalized"](on, fx, p)) end
    out[guid] = table.concat(values, " ")
    local ok, count = R[api .. "GetNamedConfigParm"](on, fx, "container_count")
    for i = 0, (ok and tonumber(count) or 0) - 1 do
      local found, child = R[api .. "GetNamedConfigParm"](on, fx, "container_item." .. i)
      if found and tonumber(child) then visit(math.floor(tonumber(child))) end
    end
  end
  for fx = 0, R[api .. "GetCount"](on) - 1 do visit(fx) end
  if track then for fx = 0, R.TrackFX_GetRecCount(track) - 1 do visit(0x1000000 + fx) end end
  return out
end

local function item_controls(item)
  local out = {}
  for t = 0, R.GetMediaItemNumTakes(item) - 1 do
    local take = R.GetMediaItemTake(item, t)
    if take then for guid, values in pairs(read_controls(nil, take)) do out[guid] = values end end
  end
  return out
end

-- Adds each plug-in's state in a chunk to out: out[plug-in ID] = { key, state }.
local function read_states(lines, out)
  local key, state, inside
  for line in lines do
    local first = line:match("^%s*(%S+)")
    if first == "<VST" or first == "<AU" or first == "<CLAP" then key, state, inside = plugin_key(line), {}, true
    elseif inside and first == ">" then
      inside = false
      if state[1] and is_preset_name(state[#state]) then state[#state] = nil end
    elseif inside then state[#state + 1] = first or ""
    elseif key and (first == "FXID" or first == "TAKEFXID") then
      local guid = line:match("{.-}")
      if guid then out[guid] = { key = key, state = table.concat(state) } end
      key = nil
    elseif first == "BYPASS" then key = nil end
  end
  return out
end

-- controls: a function that gives the positions of the controls by plug-in ID. Only called when it is needed.
local function clean_chunk(chunk, skip_items, controls)
  local out, depth, skip_until, plugin = {}, 0, nil, nil
  local loose, values = false, nil -- Inside or just after a restless plug-in.
  for line in chunk:gmatch("[^\r\n]+") do
    local first = line:match("^%s*(%S+)")
    if first and first:sub(1, 1) == "<" then
      depth = depth + 1
      if skip_items and not skip_until and first == "<ITEM" then skip_until = depth end
      if first == "<VST" or first == "<AU" or first == "<CLAP" then 
        plugin = depth
        if not skip_until and controls and restless_list()[plugin_key(line)] then
          loose = true
          out[#out + 1] = line
        end
      end
    end
    if loose and first == "BYPASS" then loose = false end
    if loose and (first == "FXID" or first == "TAKEFXID") then
      loose = false
      values = values or controls()
      out[#out + 1] = values[line:match("{.-}") or ""] or ""
    end
    if first == ">" and plugin == depth then
      plugin = nil
      if not skip_until and not loose and is_preset_name(out[#out]) then out[#out] = nil end
    end
    if not skip_until and not (loose and (plugin or first == ">")) and not (first and QUIET[first]) then out[#out + 1] = line end
    if first == ">" then
      if skip_until == depth then skip_until = nil end
      depth = depth - 1
    end
  end
  return table.concat(out, "\n")
end
M.clean_chunk = clean_chunk

-- A cache makes one pass over the session cheap. Make a new one for every pass.
function M.new_cache(proj)
  restless = nil -- Another script may have learned more.
  local cache = { proj = proj, tracks = {}, items = {}, sizes = {}, list = {}, chunks = {}, controls = {} }
  for i = 0, R.CountMediaItems(proj) - 1 do
    local item = R.GetMediaItem(proj, i)
    local at = R.GetMediaItemInfo_Value(item, "D_POSITION")
    cache.list[i + 1] = { item = item, start = at, stop = at + R.GetMediaItemInfo_Value(item, "D_LENGTH"), track = R.GetMediaItemTrack(item) }
  end
  return cache
end

-- What REAPER says about a track or an item, read once. With keep, it can be compared again after a render.
local function chunk_of(cache, thing, is_item)
  local chunk = cache.chunks[thing]
  if not chunk then
    local _
    if is_item then _, chunk = R.GetItemStateChunk(thing, "", false) else _, chunk = R.GetTrackStateChunk(thing, "", false) end
    if cache.keep then
      cache.chunks[thing] = chunk
      cache.controls[thing] = is_item and item_controls(thing) or read_controls(thing)
    end
  end
  return chunk, function() return cache.controls[thing] or (is_item and item_controls(thing) or read_controls(thing)) end
end

local function track_hash(cache, track)
  local h = cache.tracks[track]
  if h then return h end
  local chunk, controls = chunk_of(cache, track, false)
  h = M.hash(clean_chunk(chunk, true, controls))
  cache.tracks[track] = h
  return h
end

local function item_hash(cache, item)
  local h = cache.items[item]
  if h then return h end
  local chunk, controls = chunk_of(cache, item, true)
  h = M.hash(clean_chunk(chunk, false, controls))
  for t = 0, R.GetMediaItemNumTakes(item) - 1 do
    local take = R.GetMediaItemTake(item, t)
    local source = take and R.GetMediaItemTake_Source(take)
    local file = source and R.GetMediaSourceFileName(source) or ""
    if file ~= "" then
      -- The session only holds the path, so a file edited in place shows up as a new size.
      if not cache.sizes[file] then cache.sizes[file] = M.file_size(file) or 0 end
      h = M.hash(tostring(cache.sizes[file]), h)
    end
  end
  cache.items[item] = h
  return h
end

-- A short text that stays the same until something this region's sound depends on changes.
function M.fingerprint(cache, region, rules)
  local proj, rule = cache.proj, rules[region.kind]
  local parts = { region.name, string.format("%.6f", region.stop - region.start), rule.mode, tostring(rule.target),
    tostring(rule.ceiling), tostring(rule.channels), string.format("%.6f", region.loop or -1) }
  for _, e in ipairs(region.exits) do parts[#parts + 1] = string.format("%.6f", e) end
  if region.kind == "music" then parts[#parts + 1] = string.format("%.6f", R.TimeMap_GetDividedBpmAtTime(region.start)) end
  local seen, queue = {}, {}
  local function add(track)
    if track and not seen[track] then seen[track] = true queue[#queue + 1] = track end
  end
  for _, e in ipairs(cache.list) do
    if e.start < region.stop - 1e-6 and e.stop > region.start + 1e-6 then
      parts[#parts + 1] = string.format("%.6f:%x", e.start - region.start, item_hash(cache, e.item))
      add(e.track)
    end
  end
  local i = 1
  while queue[i] do
    local track = queue[i]
    add(R.GetParentTrack(track))
    for s = 0, R.GetTrackNumSends(track, 0) - 1 do
      local to = R.GetTrackSendInfo_Value(track, 0, s, "P_DESTTRACK")
      if type(to) == "userdata" then add(to) end
    end
    parts[#parts + 1] = string.format("%x", track_hash(cache, track))
    i = i + 1
  end
  parts[#parts + 1] = string.format("%x", track_hash(cache, R.GetMasterTrack(proj)))
  return string.format("%x", M.hash(table.concat(parts, "|")))
end

-- "new", "changed" or "sent".
function M.status(proj, unity, region, print)
  local _, saved = R.GetProjExtState(proj, M.EXT .. "_sent", region.guid)
  if saved == "" then return "new" end
  local path, old = saved:match("^(.*)|(%x+)$")
  if path ~= unity then return "new" end
  return old == print and "sent" or "changed"
end

-- After a render: a plug-in whose state is new although no control moved changes by itself. True if one was found.
local function learn_from_render(cache)
  local found = false
  for thing, chunk in pairs(cache.chunks) do
    local is_item = R.ValidatePtr2(cache.proj, thing, "MediaItem*")
    if is_item or R.ValidatePtr2(cache.proj, thing, "MediaTrack*") then
      local _, now
      if is_item then _, now = R.GetItemStateChunk(thing, "", false) else _, now = R.GetTrackStateChunk(thing, "", false) end
      if now ~= chunk then
        local before, after, controls = read_states(chunk:gmatch("[^\r\n]+"), {}), read_states(now:gmatch("[^\r\n]+"), {}), nil
        for guid, b in pairs(before) do
          local a = after[guid]
          if a and a.key == b.key and a.state ~= b.state then
            controls = controls or (is_item and item_controls(thing) or read_controls(thing))
            if controls[guid] == cache.controls[thing][guid] and add_restless(a.key) then found = true end
          end
        end
      end
    end
  end
  if found then cache.tracks, cache.items = {}, {} end
  return found
end

-- Right after a session opens, every plug-in should hold what the file holds. One that does not changes by itself.
function M.learn_from_file(proj, path)
  if R.IsProjectDirty(proj) ~= 0 or not R.EnumProjExtState(proj, M.EXT .. "_sent", 0) then return false end
  local f = io.open(path, "rb")
  if not f then return false end
  local saved = read_states(f:lines(), {})
  f:close()
  local live, found = {}, false
  local function read(track)
    local _, chunk = R.GetTrackStateChunk(track, "", false)
    read_states(chunk:gmatch("[^\r\n]+"), live)
  end
  read(R.GetMasterTrack(proj))
  for i = 0, R.CountTracks(proj) - 1 do read(R.GetTrack(proj, i)) end
  for guid, now in pairs(live) do
    local old = saved[guid]
    if old and old.key == now.key and old.state ~= now.state and add_restless(now.key) then found = true end
  end
  if found then M.tell_panel() end
  return found
end

-- ---------------------------------------------------------------- problems worth fixing before sending

function M.problems(proj, region, regions, cache)
  local out = {}
  local function add(text) out[#out + 1] = text end
  if region.name:match("^%s*$") then add("has no name") end
  if region.name:find('[/\\:*?"<>|]') then add("has a character that file names cannot use") end
  for _, other in ipairs(regions) do
    if other ~= region and other.name:lower() == region.name:lower() and region.name ~= "" then
      add("shares its name with another region") break
    end
  end
  local any = false
  for _, e in ipairs(cache.list) do
    if e.start < region.stop - 1e-6 and e.stop > region.start + 1e-6 then
      any = true
      if region.kind ~= "music" and e.start >= region.start - 1e-6 and e.stop > region.stop + 0.01 then
        add(string.format("cuts off the last %.2f s of an item", e.stop - region.stop)) break
      end
    end
  end
  if not any then add("is empty") end
  if region.kind == "music" then
    local beats = R.TimeMap_GetTimeSigAtTime(proj, region.start)
    local bpm = R.TimeMap_GetDividedBpmAtTime(region.start)
    local from = region.start + (region.loop or 0)
    local bars = (region.stop - from) * bpm / 60 / beats
    if math.abs(bars - math.floor(bars + 0.5)) * beats > 0.05 then
      add(string.format("loops after %.2f bars, so changes will drift off the beat", bars))
    end
  elseif region.loop or #region.exits > 0 then
    add("has loop or exit markers, which only music uses. Start the name with \"mus_\"")
  end
  local outputs, err = M.outputs(proj, region)
  if err then add(err) end
  if outputs and outputs[1].layer ~= "" and region.layer == "" then
    for _, e in ipairs(cache.list) do
      if e.start < region.stop - 1e-6 and e.stop > region.start + 1e-6 then
        local t, inside = R.GetMediaItemTrack(e.item), false
        while t and not inside do inside = M.track_name(t):match("^@") ~= nil t = R.GetParentTrack(t) end
        if not inside then add("has items outside its \"@\" tracks, which Unity will not get") break end
      end
    end
  end
  return out
end

-- ---------------------------------------------------------------- rendering

local NUMBER_KEYS = { "RENDER_SETTINGS", "RENDER_BOUNDSFLAG", "RENDER_CHANNELS", "RENDER_SRATE", "RENDER_STARTPOS", "RENDER_ENDPOS",
  "RENDER_TAILFLAG", "RENDER_TAILMS", "RENDER_ADDTOPROJ", "RENDER_DITHER", "RENDER_NORMALIZE", "RENDER_NORMALIZE_TARGET", "RENDER_BRICKWALL" }
local TEXT_KEYS = { "RENDER_FILE", "RENDER_PATTERN", "RENDER_FORMAT", "RENDER_FORMAT2" }
local MODES = { integrated = 0, rms = 2, peak = 4, truepeak = 6, momentary = 8, shortterm = 10 }

local function save_render_settings(proj)
  local saved = { numbers = {}, texts = {}, tracks = {} }
  for _, k in ipairs(NUMBER_KEYS) do saved.numbers[k] = R.GetSetProjectInfo(proj, k, 0, false) end
  for _, k in ipairs(TEXT_KEYS) do local _, s = R.GetSetProjectInfo_String(proj, k, "", false) saved.texts[k] = s end
  for i = 0, R.CountTracks(proj) - 1 do
    local t = R.GetTrack(proj, i)
    if R.IsTrackSelected(t) then saved.tracks[#saved.tracks + 1] = t end
  end
  return saved
end

local function select_only(proj, tracks)
  for i = 0, R.CountTracks(proj) - 1 do R.SetTrackSelected(R.GetTrack(proj, i), false) end
  for _, t in ipairs(tracks) do if R.ValidatePtr2(proj, t, "MediaTrack*") then R.SetTrackSelected(t, true) end end
end

local function restore_render_settings(proj, saved)
  if not R.ValidatePtr(proj, "ReaProject*") then return end
  for _, k in ipairs(NUMBER_KEYS) do R.GetSetProjectInfo(proj, k, saved.numbers[k], true) end
  for _, k in ipairs(TEXT_KEYS) do R.GetSetProjectInfo_String(proj, k, saved.texts[k], true) end
  select_only(proj, saved.tracks)
end

local function linear(db) return 10 ^ (db / 20) end

local function set_job(proj, job, folder)
  local function number(k, v) R.GetSetProjectInfo(proj, k, v, true) end
  local function text(k, v) R.GetSetProjectInfo_String(proj, k, v, true) end
  number("RENDER_SETTINGS", job.track and 128 or 0)
  number("RENDER_BOUNDSFLAG", 0)
  number("RENDER_STARTPOS", job.region.start)
  number("RENDER_ENDPOS", job.region.stop)
  number("RENDER_CHANNELS", job.rule.channels)
  number("RENDER_SRATE", 0)
  number("RENDER_TAILFLAG", 0)
  number("RENDER_ADDTOPROJ", 0)
  number("RENDER_DITHER", 0)
  -- Layers keep the balance of the mix. Making each one equally loud would undo it.
  if job.rule.mode == "off" or job.layer ~= "" or not MODES[job.rule.mode] then
    number("RENDER_NORMALIZE", 0)
  else
    number("RENDER_NORMALIZE", 1 | MODES[job.rule.mode] | 64 | 128)
    number("RENDER_NORMALIZE_TARGET", linear(job.rule.target))
    number("RENDER_BRICKWALL", linear(job.rule.ceiling))
  end
  text("RENDER_FORMAT", "ZXZhdxgAAA==") -- 24-bit WAV
  text("RENDER_FORMAT2", "")
  text("RENDER_FILE", folder)
  text("RENDER_PATTERN", job.stem)
  select_only(proj, job.track and { job.track } or {})
  local _, targets = R.GetSetProjectInfo_String(proj, "RENDER_TARGETS", "", false)
  local found = {}
  for path in (targets or ""):gmatch("[^;]+") do found[#found + 1] = path end
  return #found == 1 and found[1] or folder .. "/" .. job.stem .. ".wav"
end

-- A WAV that is still being written has a size in its header that does not match the file yet.
function M.wav_ready(path)
  local f = io.open(path, "rb")
  if not f then return false end
  local head = f:read(12) or ""
  local size = f:seek("end")
  f:close()
  if #head < 12 or size <= 44 then return false end
  local tag = head:sub(1, 4)
  if tag == "RF64" then return true end
  if tag ~= "RIFF" then return false end
  local said = string.unpack("<I4", head, 5) + 8
  return said == size or said + 1 == size
end

-- True when every sample in a WAV is zero.
local function is_silent(path)
  local f = io.open(path, "rb")
  if not f then return false end
  f:seek("set", 12)
  while true do
    local head = f:read(8)
    if not head or #head < 8 then f:close() return false end
    local id, size = string.unpack("<c4I4", head)
    if id == "data" then break end
    f:seek("cur", size + size % 2)
  end
  local block = f:read(1 << 20)
  while block do
    if block:find("[^\0]") then f:close() return false end
    block = f:read(1 << 20)
  end
  f:close()
  return true
end

-- What was sent is not an edit, so REAPER does not count it as a change. This tells an open panel to look again.
function M.tell_panel() R.SetExtState(M.EXT, "news", tostring(R.time_precise()), false) end

M.busy = false -- This script is sending.

-- Two sends at once would mix up each other's render settings, so the whole of REAPER sends one at a time.
local LOCK = "sending"
function M.sending() return M.busy or R.GetExtState(M.EXT, LOCK) ~= "" end
local function lock()
  M.busy = true
  R.SetExtState(M.EXT, LOCK, "1", false)
end
local function unlock()
  if M.busy then R.DeleteExtState(M.EXT, LOCK, false) end
  M.busy = false
end

-- REAPER remembers every folder it renders to. Always the same one keeps its list of recent folders clean.
local function render_folder(unity)
  local folder = unity .. "/Library/AudioCenter/Rendering"
  R.RecursiveCreateDirectory(folder, 0)
  R.EnumerateFiles(folder, -1)
  local old, i = {}, 0
  local name = R.EnumerateFiles(folder, 0)
  while name do
    -- Left by a send that was cut off.
    local at = tonumber(name:match("^(%d+)%-%d+_%d+"))
    if at and os.time() - at > 3600 then old[#old + 1] = name end
    i = i + 1
    name = R.EnumerateFiles(folder, i)
  end
  for _, n in ipairs(old) do os.remove(folder .. "/" .. n) end
  return folder
end

-- Renders regions one by one and hands them to Unity. Runs across defer cycles.
-- options: progress(done, total, name), finished(sent, errors)
function M.send(proj, rpp, unity, regions, options)
  options = options or {}
  if M.sending() then
    if options.finished then options.finished(0, { "Another send is still running." }) end
    return
  end
  local rules, cache, jobs, errors = M.rules(unity), M.new_cache(proj), {}, {}
  cache.keep = true
  local prints = {}
  for _, region in ipairs(regions) do
    local outputs, err = M.outputs(proj, region)
    if region.name:match("^%s*$") then outputs, err = nil, "A region at " .. R.format_timestr(region.start, "") .. " has no name." end
    if outputs then
      prints[region.guid] = M.fingerprint(cache, region, rules)
      for _, o in ipairs(outputs) do
        jobs[#jobs + 1] = { region = region, rule = rules[region.kind], name = o.name, layer = o.layer, track = o.track,
          stem = string.format("%03d", #jobs + 1) }
      end
    else errors[#errors + 1] = region.name .. ": " .. err end
  end
  local function finish(sent)
    unlock()
    if options.finished then options.finished(sent, errors) end
  end
  if #jobs == 0 then return finish(0) end

  local id = os.time() .. "-" .. math.random(1000, 9999)
  local batch, rendering = unity .. "/Library/AudioCenter/Incoming/" .. id, render_folder(unity)
  R.RecursiveCreateDirectory(batch, 0)
  for _, job in ipairs(jobs) do job.stem = id .. "_" .. job.stem end
  local saved, done = save_render_settings(proj), {}
  local restored = false
  local function restore()
    if restored then return end
    restored = true
    restore_render_settings(proj, saved)
    R.UpdateArrange()
  end
  lock()
  M.on_exit = function() restore() unlock() end

  -- REAPER does not run atexit after a script error, so an error must not leave the lock or the render settings behind.
  local function careful(step)
    local ok, err = xpcall(step, debug.traceback)
    if ok then return end
    restore()
    M.on_exit = nil
    unlock()
    errors[#errors + 1] = "The send stopped because of an error: " .. tostring(err):match("[^\r\n]*")
    R.ShowConsoleMsg("Audio Center: " .. tostring(err) .. "\n")
    if options.finished then options.finished(0, errors) end
  end

  local function deliver()
    restore()
    M.on_exit = nil
    -- One silent layer can be meant. A region with no sound at all is a mistake, and must not replace good audio in Unity.
    local heard, kept = {}, {}
    for _, job in ipairs(done) do if not job.silent then heard[job.region.guid] = true end end
    for _, job in ipairs(done) do
      local guid = job.region.guid
      if heard[guid] then kept[#kept + 1] = job
      else
        if heard[guid] == nil then
          heard[guid] = false
          errors[#errors + 1] = job.region.name .. " was not sent, because it is silent. Look for a muted track or missing media."
        end
        job.ok = false
        os.remove(batch .. "/" .. job.file)
      end
    end
    done = kept
    if #done == 0 then
      os.remove(batch)
      return finish(0)
    end
    local items, complete = {}, {}
    for _, job in ipairs(jobs) do complete[job.region.guid] = (complete[job.region.guid] ~= false) and job.ok == true end
    for _, job in ipairs(done) do
      local region = job.region
      local beats = R.TimeMap_GetTimeSigAtTime(proj, region.start)
      local _, asset = R.GetProjExtState(proj, M.EXT .. "_asset", region.guid)
      items[#items + 1] = { region = region.guid, asset = asset, name = region.base, kind = region.kind, file = job.file,
        layer = job.layer, length = region.stop - region.start + 0.0, bpm = R.TimeMap_GetDividedBpmAtTime(region.start) + 0.0,
        beats = math.floor(beats), loopAt = (region.loop or -1) + 0.0, exits = region.exits, position = region.start + 0.0 }
    end
    -- The note is written last, so Unity never sees a delivery that is still on its way.
    local ok, err = write_all(batch .. "/note.tmp", M.json({ version = 1, rpp = rpp, items = items }))
    if ok then ok, err = os.rename(batch .. "/note.tmp", batch .. "/note.json") end
    if not ok then
      errors[#errors + 1] = "The note for Unity could not be written: " .. tostring(err)
      return finish(0)
    end
    if learn_from_render(cache) then
      for _, region in ipairs(regions) do if prints[region.guid] then prints[region.guid] = M.fingerprint(cache, region, rules) end end
    end
    for guid, whole in pairs(complete) do
      if whole then R.SetProjExtState(proj, M.EXT .. "_sent", guid, unity .. "|" .. prints[guid]) end
    end
    R.MarkProjectDirty(proj)
    M.tell_panel()
    finish(#done)
  end

  local index = 0
  local function next_job()
    index = index + 1
    local job = jobs[index]
    if not job then return deliver() end
    if not R.ValidatePtr(proj, "ReaProject*") then
      errors[#errors + 1] = "The session was closed."
      M.on_exit = nil
      return finish(0)
    end
    if options.progress then options.progress(index - 1, #jobs, job.name) end
    R.SelectProjectInstance(proj)
    local path = set_job(proj, job, rendering)
    -- REAPER takes media offline while another app is in front, and offline media renders as silence.
    R.Main_OnCommand(40101, 0) -- Set all media online.
    R.Main_OnCommand(42230, 0) -- Render with the most recent settings and close the window.
    local began, last, steady = R.time_precise(), -1, 0
    local function wait()
      local size = M.file_size(path)
      if size and size == last and M.wav_ready(path) then steady = steady + 1 else steady = 0 end
      if size and size ~= last then began = R.time_precise() end
      last = size or -1
      if steady >= 2 then
        job.file, job.silent = path:match("([^/\\_]+)$"), is_silent(path)
        local moved, why = os.rename(path, batch .. "/" .. job.file)
        if moved then
          job.ok = true
          done[#done + 1] = job
        else
          errors[#errors + 1] = job.name .. ": " .. tostring(why)
          os.remove(path)
        end
        return next_job()
      end
      if R.time_precise() - began > 10 then
        errors[#errors + 1] = job.name .. (size and ": the file was never finished." or ": no file was made. Was the render cancelled?")
        return deliver()
      end
      R.defer(function() careful(wait) end)
    end
    R.defer(function() careful(wait) end)
  end
  careful(next_job)
end

R.atexit(function()
  if M.on_exit then M.on_exit() end
  unlock()
end)

-- Everything a Send action does around the rendering. pick: "changed", "selected" or "all".
function M.send_action(pick, options)
  options = options or {}
  if M.sending() then return M.tip("Another send is still running") end
  local proj, rpp = M.project()
  if rpp == "" then
    M.say("Save the session first. Unity keeps a link to it, so Edit in REAPER can bring you back.")
    return
  end
  local unity = M.choose_unity(proj)
  if not unity then return end
  local regions = (M.marks(proj))
  if #regions == 0 then
    M.say("This session has no regions. Put a region around each sound and name it, for example door_open_01.\n\n" ..
      "\"Audio Center - Create regions from selected items\" does it for you.")
    return
  end
  if R.AnyTrackSolo(proj) and not M.ask("A track is soloed, so only that track will be heard in Unity. Send anyway?") then return end
  if pick == "selected" then
    regions = M.selected_regions(proj)
    if #regions == 0 then M.say("Select regions first, make a time selection around them, or put the cursor inside one.") return end
  elseif pick == "changed" then
    local cache, rules, out = M.new_cache(proj), M.rules(unity), {}
    for _, r in ipairs(regions) do
      if M.status(proj, unity, r, M.fingerprint(cache, r, rules)) ~= "sent" then out[#out + 1] = r end
    end
    regions = out
    if #regions == 0 then
      if options.finished then options.finished(0, {}) else M.say("Nothing changed since the last time you sent.") end
      return
    end
  end
  M.send(proj, rpp, unity, regions, {
    progress = options.progress,
    finished = options.finished or function(sent, errors)
      if #errors > 0 then M.say(sent .. " sent to Unity.\n\n" .. table.concat(errors, "\n"))
      else M.tip(sent .. " sent to Unity") end
    end
  })
end

-- ---------------------------------------------------------------- requests from Unity

function M.open_session(rpp, guid)
  if not rpp:lower():match("%.rpp$") or not R.file_exists(rpp) then
    M.say("This session is not on this computer:\n\n" .. rpp)
    return
  end
  local found
  local i = 0
  while true do
    local proj, path = R.EnumProjects(i)
    if not proj then break end
    if path:gsub("\\", "/"):lower() == rpp:gsub("\\", "/"):lower() then found = proj break end
    i = i + 1
  end
  if found then R.SelectProjectInstance(found)
  else
    local current, path = M.project()
    local empty = path == "" and R.CountTracks(current) == 0 and R.IsProjectDirty(current) == 0
    if not empty then R.Main_OnCommand(40859, 0) end -- New project tab.
    R.Main_openProject(rpp)
  end
  local proj = M.project()
  local region = guid and guid ~= "" and M.find_region(proj, guid)
  if not region then return end
  for _, r in ipairs((M.marks(proj))) do if r.selected then M.select_region(proj, r, false) end end
  M.select_region(proj, region, true)
  R.GetSet_LoopTimeRange2(proj, true, false, region.start, region.stop, false)
  R.SetEditCurPos(region.start, true, false)
  R.Main_OnCommand(40031, 0) -- Zoom to the time selection.
  R.UpdateArrange()
end

local function end_of_work(proj)
  local last = R.GetProjectLength(proj)
  for _, r in ipairs((M.marks(proj))) do if r.stop > last then last = r.stop end end
  return last
end
M.end_of_work = end_of_work

function M.add_todo(rows)
  local proj, path = M.project()
  local where = path == "" and "the open session" or "\"" .. path:match("[^/\\]+$") .. "\""
  if not M.ask("Unity needs " .. #rows .. (#rows == 1 and " sound" or " sounds") .. ".\n\nAdd an empty, named region for each one at the end of " .. where .. "?") then return end
  R.Undo_BeginBlock()
  local at = math.ceil(end_of_work(proj) + 1)
  local color = R.ColorToNative(130, 130, 140) | 0x1000000
  for _, row in ipairs(rows) do
    local length = row.kind == "music" and 16 or row.kind == "ambience" and 10 or 2
    local guid = M.add_region(proj, at, at + length, row.name, color)
    if guid and row.asset ~= "" then R.SetProjExtState(proj, M.EXT .. "_asset", guid, row.asset) end
    at = at + length + 1
  end
  R.Undo_EndBlock("Audio Center: add regions for sounds Unity needs", -1)
  R.UpdateArrange()
end

function M.add_track(proj, name, r, g, b, folder)
  local index = R.CountTracks(proj)
  R.InsertTrackAtIndex(index, true)
  local track = R.GetTrack(proj, index)
  R.GetSetMediaTrackInfo_String(track, "P_NAME", name, true)
  if r then R.SetMediaTrackInfo_Value(track, "I_CUSTOMCOLOR", R.ColorToNative(r, g, b) | 0x1000000) end
  if folder then R.SetMediaTrackInfo_Value(track, "I_FOLDERDEPTH", folder) end
  return track
end

-- Lays out what was heard during play, in a new tab: one track for each bus, one marker for each sound.
function M.add_spotting(rows)
  R.Main_OnCommand(40859, 0)
  local proj = M.project()
  R.Undo_BeginBlock()
  R.PreventUIRefresh(1)
  local tracks = {}
  for _, row in ipairs(rows) do
    R.AddProjectMarker2(proj, false, row.time, 0, row.name, -1, 0)
    if row.clip ~= "" and R.file_exists(row.clip) then
      local bus = row.bus ~= "" and row.bus or "Sounds"
      tracks[bus] = tracks[bus] or M.add_track(proj, bus)
      local item = R.AddMediaItemToTrack(tracks[bus])
      local take = R.AddTakeToMediaItem(item)
      local source = R.PCM_Source_CreateFromFile(row.clip)
      if source then
        R.SetMediaItemTake_Source(take, source)
        local length = R.GetMediaSourceLength(source)
        R.SetMediaItemInfo_Value(item, "D_POSITION", row.time)
        R.SetMediaItemInfo_Value(item, "D_LENGTH", length)
        R.GetSetMediaItemTakeInfo_String(take, "P_NAME", row.name, true)
      end
    end
  end
  R.PreventUIRefresh(-1)
  R.Undo_EndBlock("Audio Center: lay out a play session", -1)
  R.Main_OnCommand(40047, 0) -- Build any missing peaks.
  R.UpdateArrange()
end

function M.handle_request(text)
  local todo, spot = {}, {}
  for line in text:gmatch("[^\r\n]+") do
    local p = split(line, "\t")
    if p[1] == "open" then M.open_session(p[2] or "", p[3])
    elseif p[1] == "todo" and p[2] then todo[#todo + 1] = { name = p[2], kind = p[3] or "effects", asset = p[4] or "" }
    elseif p[1] == "spot" and tonumber(p[2]) then spot[#spot + 1] = { time = tonumber(p[2]), name = p[3] or "", bus = p[4] or "", clip = p[5] or "" } end
  end
  if #todo > 0 then M.add_todo(todo) end
  if #spot > 0 then M.add_spotting(spot) end
end

-- ---------------------------------------------------------------- music from another DAW

M.AUDIO_FILES = { wav = true, wave = true, aif = true, aiff = true, flac = true, mp3 = true, ogg = true }
local SEP = "[%s_%-%.]"
-- What a full mix is called when the stems come with one.
local FULL_MIX = { [""] = true, stereo_out = true, master = true, mix = true, full_mix = true, fullmix = true, full = true, main = true }

function M.slug(s)
  return (s:lower():gsub("[^%w]+", "_"):gsub("^_+", ""):gsub("_+$", ""))
end

local function shared_start(names)
  local p = names[1]
  for k = 2, #names do
    local n = 0
    while n < #p and n < #names[k] and p:sub(n + 1, n + 1):lower() == names[k]:sub(n + 1, n + 1):lower() do n = n + 1 end
    p = p:sub(1, n)
  end
  -- Back to a whole word, so "Strings" and "Strings Hi" are not cut into "Strings" and " Hi" by accident.
  if p ~= "" and not p:match(SEP .. "$") then
    for _, name in ipairs(names) do
      local next_char = name:sub(#p + 1, #p + 1)
      if next_char ~= "" and not next_char:match(SEP) then return p:match("^(.*" .. SEP .. ")") or "" end
    end
  end
  return p
end

-- Reads a folder of stems. What the file names share is the piece, what differs is the layer:
-- "Battle - Drums.wav" and "Battle - Bass.wav" give the piece "battle" with layers "drums" and "bass".
-- A full mix ("Battle - Stereo Out.wav", or "Battle.wav" beside the stems) is left out.
function M.read_stems(folder)
  folder = folder:gsub("[/\\]+$", "")
  local stems = { folder = folder, layers = {}, skipped = {} }
  local list, i = {}, 0
  R.EnumerateFiles(folder, -1) -- Forget REAPER's cached listing.
  while true do
    local file = R.EnumerateFiles(folder, i)
    if not file then break end
    local ext = file:match("%.([^%.]+)$")
    if ext and M.AUDIO_FILES[ext:lower()] and not file:match("^%.") then
      list[#list + 1] = { file = file, bare = (file:gsub("%.[^%.]+$", "")) }
    end
    i = i + 1
  end
  table.sort(list, function(a, b) return a.file:lower() < b.file:lower() end)
  local function path(e) return folder .. "/" .. e.file end
  -- A tempo written in a file or folder name, like "Battle 120bpm".
  local names = { folder:match("([^/\\]+)$") or "" }
  for _, e in ipairs(list) do names[#names + 1] = e.bare end
  for _, words in ipairs(names) do
    local bpm = tonumber(words:match("(%d+%.?%d*)%s*[Bb][Pp][Mm]"))
    if bpm and bpm >= 20 and bpm <= 400 then stems.bpm = bpm break end
  end
  if #list == 0 then return stems end
  table.remove(names, 1)
  local prefix = #list > 1 and shared_start(names) or list[1].bare
  local rest = {}
  for _, e in ipairs(list) do
    local layer = M.slug(e.bare:sub(#prefix + 1))
    if #list > 1 and FULL_MIX[layer] then stems.skipped[#stems.skipped + 1] = e.file
    else rest[#rest + 1] = { e = e, layer = layer } end
  end
  if #rest == 0 then rest[1] = { e = list[1], layer = "" } table.remove(stems.skipped, 1) end
  if #list == 1 then rest[1].layer = "" end
  local seen = {}
  for _, x in ipairs(rest) do
    local layer, n = x.layer, 1
    while seen[layer] do n = n + 1 layer = x.layer .. "_" .. n end
    seen[layer] = true
    stems.layers[#stems.layers + 1] = { path = path(x.e), file = x.e.file, layer = layer }
  end
  local piece = M.slug(prefix):gsub("_?%d+%.?%d*_?bpm", ""):gsub("^_+", ""):gsub("_+$", "")
  if piece == "" then piece = M.slug(folder:match("([^/\\]+)$") or "music") end
  stems.piece = piece
  return stems
end

local function same_file(a, b)
  local fa, fb = io.open(a, "rb"), io.open(b, "rb")
  local same = fa ~= nil and fb ~= nil
  while same do
    local x, y = fa:read(1 << 20), fb:read(1 << 20)
    if x ~= y then same = false elseif not x then break end
  end
  if fa then fa:close() end
  if fb then fb:close() end
  return same
end

local function copy_file(from, to)
  local a = io.open(from, "rb")
  if not a then return false end
  local b = io.open(to, "wb")
  if not b then a:close() return false end
  while true do
    local chunk = a:read(1 << 20)
    if not chunk then break end
    b:write(chunk)
  end
  a:close()
  b:close()
  return true
end

-- A copy beside the session, so the export folder can be emptied. A file that changed gets a new name,
-- because REAPER may still be playing the old one.
local function keep_copy(proj, piece, from)
  local dir = R.GetProjectPathEx(proj) .. "/" .. piece
  if from:sub(1, #dir + 1) == dir .. "/" then return from end
  R.RecursiveCreateDirectory(dir, 0)
  local file = from:match("([^/\\]+)$")
  local stem, ext = file:match("^(.*)(%.[^%.]+)$")
  local to, n = dir .. "/" .. file, 1
  while M.file_size(to) do
    if same_file(from, to) then return to end
    n = n + 1
    to = string.format("%s/%s (%d)%s", dir, stem, n, ext)
  end
  return copy_file(from, to) and to or nil
end

local function find_track(proj, name)
  for i = 0, R.CountTracks(proj) - 1 do
    local track = R.GetTrack(proj, i)
    if M.track_name(track):lower() == name:lower() then return track end
  end
end

-- Puts the file on the track at that time: the item already there gets the new audio, or a new item is made.
local function place(track, file, at, title)
  local item
  for i = 0, R.CountTrackMediaItems(track) - 1 do
    local it = R.GetTrackMediaItem(track, i)
    if math.abs(R.GetMediaItemInfo_Value(it, "D_POSITION") - at) < 1e-3 then item = it break end
  end
  local source = R.PCM_Source_CreateFromFile(file)
  if not source then return nil end
  local take = item and R.GetActiveTake(item)
  if not take then
    item = item or R.AddMediaItemToTrack(track)
    take = R.AddTakeToMediaItem(item)
  end
  local old = R.GetMediaItemTake_Source(take)
  R.SetMediaItemTake_Source(take, source)
  if old then R.PCM_Source_Destroy(old) end
  local length = R.GetMediaSourceLength(source)
  R.SetMediaItemTakeInfo_Value(take, "D_STARTOFFS", 0)
  R.GetSetMediaItemTakeInfo_String(take, "P_NAME", title, true)
  R.SetMediaItemInfo_Value(item, "D_POSITION", at)
  R.SetMediaItemInfo_Value(item, "D_LENGTH", length)
  R.UpdateItemInProject(item)
  return length
end

local LAYER_COLORS = { { 90, 160, 230 }, { 120, 200, 120 }, { 230, 150, 80 }, { 200, 110, 200 }, { 230, 210, 90 }, { 100, 200, 200 } }

local function bar_at(proj, time)
  local in_bar, bar, bar_beats = R.TimeMap2_timeToBeats(proj, time)
  return bar, in_bar / bar_beats
end

-- Lays stems out as one piece of music: a track for each layer, one region that ends on a bar, the tempo
-- at its start, and the intro and exit cues. A piece of that name already in the session keeps its place
-- and markers and gets the new audio.
-- options: name, bpm, num, denom, intro (bars), every (bars between exit cues). Returns notes for the user.
function M.import_stems(proj, stems, options)
  local regions = M.marks(proj)
  local existing
  for _, r in ipairs(regions) do if r.name:lower() == options.name:lower() then existing = r end end
  local start = 0
  if existing then start = existing.start
  else
    local last = 0
    for i = 0, R.CountMediaItems(proj) - 1 do
      local item = R.GetMediaItem(proj, i)
      last = math.max(last, R.GetMediaItemInfo_Value(item, "D_POSITION") + R.GetMediaItemInfo_Value(item, "D_LENGTH"))
    end
    for _, r in ipairs(regions) do last = math.max(last, r.stop) end
    if last > 0 then start = R.TimeMap2_beatsToTime(proj, 0, (bar_at(proj, last)) + 2) end
  end

  local index, found = R.FindTempoTimeSigMarker(proj, start + 1e-6), -1
  if index >= 0 then
    local _, at = R.GetTempoTimeSigMarker(proj, index)
    if math.abs(at - start) < 1e-6 then found = index end
  end
  R.SetTempoTimeSigMarker(proj, found, start, -1, -1, options.bpm, options.num, options.denom, false)
  R.UpdateTimeline()

  local notes, longest, layers = {}, 0, {}
  for k, s in ipairs(stems.layers) do
    local track_name = s.layer == "" and options.name or "@" .. s.layer
    local track = find_track(proj, track_name)
    if not track then
      local c = LAYER_COLORS[(k - 1) % #LAYER_COLORS + 1]
      track = M.add_track(proj, track_name, c[1], c[2], c[3])
    end
    local file = keep_copy(proj, M.slug(options.name), s.path)
    local length = file and place(track, file, start, s.layer ~= "" and s.layer or options.name)
    if length then
      longest = math.max(longest, length)
      layers[s.layer:lower()] = true
    else notes[#notes + 1] = "Could not read " .. s.file .. "." end
  end
  if longest == 0 then return nil, "None of the stems could be read." end
  R.Main_OnCommand(40047, 0) -- Build missing peaks.

  local first = bar_at(proj, start + 1e-6)
  local last_bar, part = bar_at(proj, start + longest)
  local bars = math.max(1, last_bar - first + (part > 0.98 and 1 or 0))
  local stop = R.TimeMap2_beatsToTime(proj, 0, first + bars)
  if start + longest > stop + 0.01 then
    notes[#notes + 1] = string.format("The stems go on %.1f s past bar %d, where the region ends. That is the tail: the loop ends on the bar.",
      start + longest - stop, bars)
  end

  local color = R.ColorToNative(240, 190, 80) | 0x1000000
  if existing then
    if math.abs(existing.stop - stop) > 1e-6 then M.move_region(proj, existing, start, stop) end
  else M.add_region(proj, start, stop, options.name) end
  local had_loop, had_exits = existing and existing.loop, existing and #existing.exits > 0
  local intro = math.floor(options.intro or 0)
  if intro > 0 and intro < bars and not had_loop then
    R.AddProjectMarker2(proj, false, R.TimeMap2_beatsToTime(proj, 0, first + intro), 0, "loop", -1, color)
  end
  local every = math.floor(options.every or 0)
  if every > 0 and not had_exits then
    for b = math.max(intro, 0) + every, bars - 1, every do
      R.AddProjectMarker2(proj, false, R.TimeMap2_beatsToTime(proj, 0, first + b), 0, "exit", -1, color)
    end
  end
  if existing and (had_loop or had_exits) then notes[#notes + 1] = "Its loop marker and exit cues stayed where they were." end

  -- Layers of the old version that the new stems no longer have.
  for i = 0, R.CountTracks(proj) - 1 do
    local track = R.GetTrack(proj, i)
    local layer = M.track_name(track):match("^@%s*(.+)$")
    if layer and not layers[layer:lower()] and has_items(proj, track, start, stop) then
      notes[#notes + 1] = "\"@" .. layer .. "\" is not in the new stems but still plays in this piece. Mute or delete it if it is gone."
    end
  end
  for _, f in ipairs(stems.skipped) do notes[#notes + 1] = f .. " looks like the full mix, so it was left out." end
  return { start = start, stop = stop, bars = bars, layers = #stems.layers, notes = notes }
end

-- ---------------------------------------------------------------- listening

M.ACTIONS = { "Listen for Unity", "Panel", "Send changed regions to Unity", "Send selected regions to Unity", "Send all regions to Unity",
  "Create regions from selected items", "Number selected regions as variations", "Rename regions", "Check regions",
  "Add loop marker at cursor", "Add exit cue at cursor", "Import stems as music", "Set up tracks for game audio",
  "Choose Unity project" }

-- Puts the actions in REAPER's action list, again whenever the version, the actions or the script folder change.
function M.register(folder)
  local stamp = M.VERSION .. "|" .. #M.ACTIONS .. "|" .. folder
  if R.GetExtState(M.EXT, "registered") == stamp then return end
  for i, name in ipairs(M.ACTIONS) do R.AddRemoveReaScript(true, 0, folder .. "Audio Center - " .. name .. ".lua", i == #M.ACTIONS) end
  R.SetExtState(M.EXT, "registered", stamp, true)
end

M.STARTUP_MARK = "-- Audio Center: listen for Unity"

-- Offers once to start listening together with REAPER. Adds one line and keeps everything else in the file.
function M.offer_startup(file)
  local path = R.GetResourcePath() .. "/Scripts/__startup.lua"
  local text = read_all(path) or ""
  if text:find(M.STARTUP_MARK, 1, true) or R.GetExtState(M.EXT, "asked_startup") == "1" then return end
  R.SetExtState(M.EXT, "asked_startup", "1", true)
  if not M.ask("Start listening for Unity every time REAPER starts?\n\nThis adds one line to Scripts/__startup.lua.") then return end
  if text ~= "" and not text:match("\n$") then text = text .. "\n" end
  write_all(path, text .. string.format("pcall(dofile, %q) %s\n", file, M.STARTUP_MARK))
end

-- Only the newest listener stays alive, so starting it twice does no harm.
-- with_reaper: started together with REAPER, so the sessions that are open now have just been opened.
function M.listen(with_reaper)
  local mine, dir, last, known = R.genGuid(""), M.data_dir(), 0, {}
  local function look_at_sessions(learn)
    local open, i = {}, 0
    local proj, path = R.EnumProjects(0)
    while proj do
      open[tostring(proj)] = path
      if learn and path ~= "" and known[tostring(proj)] ~= path then pcall(M.learn_from_file, proj, path) end
      i = i + 1
      proj, path = R.EnumProjects(i)
    end
    known = open
  end
  look_at_sessions(with_reaper)
  R.SetExtState(M.EXT, "listener", mine, false)
  local function tick()
    if R.GetExtState(M.EXT, "listener") ~= mine then return end
    local now = R.time_precise()
    if now - last >= 0.5 then
      last = now
      if not M.sending() then look_at_sessions(true) end
      write_all(dir .. "/listening.txt", tostring(os.time()))
      R.EnumerateFiles(dir .. "/requests", -1) -- Forget REAPER's cached listing.
      local name = R.EnumerateFiles(dir .. "/requests", 0)
      local i = 0
      while name and not name:match("%.tsv$") do i = i + 1 name = R.EnumerateFiles(dir .. "/requests", i) end
      if name then
        local path = dir .. "/requests/" .. name
        local text = read_all(path)
        os.remove(path) -- First, so that a request that fails is not tried for ever.
        if text then
          local ok, err = pcall(M.handle_request, text)
          if not ok then R.ShowConsoleMsg("Audio Center: " .. tostring(err) .. "\n") end
        end
      end
    end
    R.defer(tick)
  end
  tick()
end

return M
