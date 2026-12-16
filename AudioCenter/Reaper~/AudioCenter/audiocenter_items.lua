-- @noindex
-- What the item tools of Audio Center share: rolling, copying, cutting and measuring items.
local R = reaper
return function(M)
local I = {}

local function get(item, key) return R.GetMediaItemInfo_Value(item, key) end
local function set(item, key, value) R.SetMediaItemInfo_Value(item, key, value) end
local function tget(take, key) return R.GetMediaItemTakeInfo_Value(take, key) end
local function tset(take, key, value) R.SetMediaItemTakeInfo_Value(take, key, value) end
local function db(x) return 10 ^ (x / 20) end
local function clamp(x, low, high) return math.max(low, math.min(high, x)) end

local function entry(item)
  local at = get(item, "D_POSITION")
  return { item = item, track = R.GetMediaItemTrack(item), start = at, stop = at + get(item, "D_LENGTH") }
end

function I.selected(proj)
  local list = {}
  for i = 0, R.CountSelectedMediaItems(proj) - 1 do list[#list + 1] = entry(R.GetSelectedMediaItem(proj, i)) end
  return list
end

function I.bounds(list)
  local from, to = math.huge, -math.huge
  for _, e in ipairs(list) do from, to = math.min(from, e.start), math.max(to, e.stop) end
  return from, to
end

-- Items that touch or overlap, on any track, are one sound: { start, stop, the items }.
function I.groups(list, apart)
  local groups = {}
  if apart then
    for _, e in ipairs(list) do groups[#groups + 1] = { start = e.start, stop = e.stop, e } end
    return groups
  end
  table.sort(list, function(a, b) return a.start < b.start end)
  for _, e in ipairs(list) do
    local g = groups[#groups]
    if g and e.start <= g.stop + 1e-4 then g[#g + 1] = e g.stop = math.max(g.stop, e.stop)
    else groups[#groups + 1] = { start = e.start, stop = e.stop, e } end
  end
  return groups
end

function I.name_of(proj, list)
  local from = I.bounds(list)
  for _, r in ipairs((M.marks(proj))) do if math.abs(r.start - from) < 0.05 and r.name ~= "" then return M.base_name(r.name) end end
  local take = R.GetActiveTake(list[1].item)
  local name = take and M.base_name((R.GetTakeName(take):gsub("%.%w+$", ""))) or ""
  return name ~= "" and name or "sound"
end

function I.select_only(proj, items)
  for i = R.CountSelectedMediaItems(proj) - 1, 0, -1 do set(R.GetSelectedMediaItem(proj, i), "B_UISEL", 0) end
  for _, item in ipairs(items) do set(item, "B_UISEL", 1) end
end

-- One step in Undo. An error still leaves REAPER's screen and undo list in order.
function I.edit(title, work)
  R.Undo_BeginBlock()
  R.PreventUIRefresh(1)
  local ok, err = xpcall(work, debug.traceback)
  R.PreventUIRefresh(-1)
  R.Undo_EndBlock("Audio Center: " .. title, -1)
  R.UpdateArrange()
  if not ok then R.ShowConsoleMsg("\nAudio Center: " .. tostring(err) .. "\n") end
  return ok
end

-- Only items that hold audio.
function I.audio(list)
  local out = {}
  for _, e in ipairs(list) do
    local take = R.GetActiveTake(e.item)
    if take and not R.TakeIsMIDI(take) then out[#out + 1] = e end
  end
  return out
end

-- One region for each span. Numbers them when there are several or when the name is taken.
function I.add_regions(proj, spans, name)
  local taken, n = {}, 0
  for _, r in ipairs((M.marks(proj))) do taken[r.name:lower()] = true end
  local numbered = #spans > 1 or taken[name:lower()]
  for _, g in ipairs(spans) do
    local full = name
    if numbered then repeat n = n + 1 full = string.format("%s_%02d", name, n) until not taken[full:lower()] end
    taken[full:lower()] = true
    M.add_region(proj, g.start, g.stop, full)
  end
end

-- ---------------------------------------------------------------- rolling

math.randomseed(math.floor(R.time_precise() * 1000) % 2147483647)

I.CLEAR = { volume = 0, pitch = 0, time = 0, pan = 0, start = 0, shorten = 0, reverse = 0 }
I.PRESETS = {
  { "Subtle",  { volume = 1,   pitch = 0.3, time = 5,  pan = 0,  start = 0,  shorten = 0,  reverse = 0 } },
  { "Natural", { volume = 2.5, pitch = 1,   time = 15, pan = 10, start = 0,  shorten = 5,  reverse = 0 } },
  { "Wild",    { volume = 6,   pitch = 5,   time = 60, pan = 60, start = 20, shorten = 30, reverse = 30 } },
  { "Clear",   I.CLEAR },
}

-- From -range to +range. "middle" makes large steps rare.
function I.spread(range, middle)
  local r = middle and (math.random() + math.random() + math.random()) / 3 or math.random()
  return (r * 2 - 1) * range
end

function I.roll(s)
  return {
    db = I.spread(s.volume, s.middle), semitones = I.spread(s.pitch, s.middle), time = I.spread(s.time, s.middle) / 1000,
    pan = I.spread(s.pan, s.middle) / 100, start = math.random() * s.start / 1000, shorten = math.random() * s.shorten / 100,
    reverse = math.random() * 100 < s.reverse,
  }
end

-- Changes one item. "from" is where its sound starts, so that items of one sound keep their places in it.
function I.apply(proj, item, dice, s, from)
  local at, length = get(item, "D_POSITION"), get(item, "D_LENGTH")
  local takes = R.GetMediaItemNumTakes(item)
  if s.takes and takes > 1 then
    local pick = R.GetMediaItemTake(item, math.random(0, takes - 1))
    if pick then R.SetActiveTake(pick) end
  end
  local take = R.GetActiveTake(item)
  local audio = take and not R.TakeIsMIDI(take)
  local speed = 1
  if take then
    tset(take, "D_VOL", tget(take, "D_VOL") * db(dice.db))
    tset(take, "D_PAN", clamp(tget(take, "D_PAN") + dice.pan, -1, 1))
  end
  if audio and dice.semitones ~= 0 then
    local rate = tget(take, "D_PLAYRATE")
    -- An item that is already stretched keeps its speed. Only its pitch moves.
    if s.tape and (tget(take, "B_PPITCH") == 0 or math.abs(rate - 1) < 1e-9) then
      speed = 2 ^ (dice.semitones / 12)
      tset(take, "B_PPITCH", 0)
      tset(take, "D_PLAYRATE", rate * speed)
      length = length / speed
      for _, key in ipairs({ "D_FADEINLEN", "D_FADEOUTLEN" }) do set(item, key, get(item, key) / speed) end
    else tset(take, "D_PITCH", tget(take, "D_PITCH") + dice.semitones) end
  end
  if audio and dice.start > 0 then
    local cut = math.min(dice.start, length / 4)
    tset(take, "D_STARTOFFS", tget(take, "D_STARTOFFS") + cut * tget(take, "D_PLAYRATE"))
    length = length - cut
    set(item, "D_FADEINLEN", math.max(get(item, "D_FADEINLEN"), 0.002))
  end
  if dice.shorten > 0 then
    length = length * (1 - dice.shorten)
    set(item, "D_FADEOUTLEN", math.max(get(item, "D_FADEOUTLEN"), math.min(0.03, length / 4)))
  end
  set(item, "D_LENGTH", length)
  set(item, "D_POSITION", math.max(0, from + (at - from) / speed + dice.time))
  if audio and dice.reverse then
    local before = {}
    for i = 0, R.CountSelectedMediaItems(proj) - 1 do before[#before + 1] = R.GetSelectedMediaItem(proj, i) end
    I.select_only(proj, { item })
    R.Main_OnCommandEx(41051, 0, proj) -- Item properties: Toggle take reverse
    I.select_only(proj, before)
  end
end

-- Rolls the selected items again from how they were, so pressing it ten times does not add up ten changes.
-- memory: item -> { before, after }. Work done by hand since the last roll becomes the new start.
local function state(item)
  local _, chunk = R.GetItemStateChunk(item, "", false)
  return chunk
end
local function same(a, b) return (a:gsub("\nSEL %d", "")) == (b:gsub("\nSEL %d", "")) end

function I.put_back(proj, memory, list)
  local n = 0
  for _, e in ipairs(list) do
    local m = memory[e.item]
    if m and same(state(e.item), m.after) then
      R.SetItemStateChunk(e.item, m.before, false)
      set(e.item, "B_UISEL", 1)
      n = n + 1
    end
    memory[e.item] = nil
  end
  return n
end

function I.humanize(proj, list, s, memory)
  I.put_back(proj, memory, list)
  for i, e in ipairs(list) do list[i] = entry(e.item) end
  for _, g in ipairs(I.groups(list, not s.together)) do
    local dice = I.roll(s)
    for _, e in ipairs(g) do
      local before = state(e.item)
      I.apply(proj, e.item, dice, s, g.start)
      memory[e.item] = { before = before, after = state(e.item) }
    end
  end
end

-- ---------------------------------------------------------------- copies

-- Copies have their own ids and their own item groups, so moving one copy leaves the others alone.
function I.copier(proj)
  local highest = 0
  for i = 0, R.CountMediaItems(proj) - 1 do highest = math.max(highest, get(R.GetMediaItem(proj, i), "I_GROUPID")) end
  return function()
    local groups = {}
    return function(e, at)
      local chunk = state(e.item):gsub("{%x+%-%x+%-%x+%-%x+%-%x+}", function() return R.genGuid("") end)
      local copy = R.AddMediaItemToTrack(e.track)
      R.SetItemStateChunk(copy, chunk, false)
      set(copy, "D_POSITION", at)
      set(copy, "B_UISEL", 0)
      local group = get(e.item, "I_GROUPID")
      if group > 0 then
        if not groups[group] then highest = highest + 1 groups[group] = highest end
        set(copy, "I_GROUPID", groups[group])
      end
      return copy
    end
  end
end

-- The selected items are one sound. Adds changed copies at the end of the session, each in a numbered region.
function I.variations(proj, list, s, name, total)
  local from, to = I.bounds(list)
  local original
  for _, r in ipairs((M.marks(proj))) do
    if math.abs(r.start - from) < 0.05 and math.abs(r.stop - to) < 0.5 then original = r end
  end
  if original then M.rename_region(proj, original, name .. "_01") else M.add_region(proj, from, to, name .. "_01") end
  local tail = original and math.max(0, original.stop - to) or 0
  local at, new_copy = M.end_of_work(proj) + 1, I.copier(proj)
  for n = 2, total do
    local copy, last, dice = new_copy(), at, I.roll(s)
    -- Copies start exactly at their region. Timing moves the parts of a sound against each other.
    dice.time = 0
    for _, e in ipairs(list) do
      local item = copy(e, at + e.start - from)
      local takes = R.GetMediaItemNumTakes(item)
      if takes > 1 and not s.takes then
        local next_take = R.GetMediaItemTake(item, (math.floor(get(item, "I_CURTAKE")) + n - 1) % takes)
        if next_take then R.SetActiveTake(next_take) end
      end
      local own = dice
      if not s.together then own = I.roll(s) own.time = 0 end
      I.apply(proj, item, own, s, at)
      if #list > 1 then set(item, "D_POSITION", math.max(at, get(item, "D_POSITION") + I.spread(s.time, s.middle) / 1000)) end
      last = math.max(last, get(item, "D_POSITION") + get(item, "D_LENGTH"))
    end
    M.add_region(proj, at, last + tail, string.format("%s_%02d", name, n))
    at = last + tail + 1
  end
end

-- Fills a new stretch at the end of the session with changed copies of the selected sounds.
function I.scatter(proj, list, s, name, count, seconds)
  local groups, at, new_copy = I.groups(list), M.end_of_work(proj) + 1, I.copier(proj)
  local last, stop = 0, at + seconds
  for n = 1, count do
    local pick = math.random(1, #groups)
    if pick == last and #groups > 1 then pick = (pick + math.random(1, #groups - 1) - 1) % #groups + 1 end
    last = pick
    local g, copy, dice = groups[pick], new_copy(), I.roll(s)
    dice.time = 0
    -- One in each slot, at a random place in it, so they neither bunch up nor sound like a clock.
    local room = math.max(0, seconds - (g.stop - g.start))
    local place = at + math.min(room, (n - 1 + math.random()) * seconds / count)
    for _, e in ipairs(g) do
      local item = copy(e, place + e.start - g.start)
      I.apply(proj, item, dice, s, place)
      set(item, "I_MIXFLAG", 1) -- Copies on one track may overlap.
      stop = math.max(stop, get(item, "D_POSITION") + get(item, "D_LENGTH"))
    end
  end
  M.add_region(proj, at, stop, name)
end

-- ---------------------------------------------------------------- listening to items

local RATE, STEP = 16000, 80 -- 5 ms a step

-- The loudest sample of every 5 ms of the active take. nil when there is no audio.
function I.levels(item)
  local take = R.GetActiveTake(item)
  if not take or R.TakeIsMIDI(take) then return end
  local channels = clamp(R.GetMediaSourceNumChannels(R.GetMediaItemTake_Source(take)), 1, 2)
  local steps = math.floor(get(item, "D_LENGTH") * RATE / STEP)
  local accessor, levels, loudest = R.CreateTakeAudioAccessor(take), {}, 0
  local block = 50
  local buffer = R.new_array(block * STEP * channels)
  for first = 0, steps - 1, block do
    buffer.clear()
    local got = R.GetAudioAccessorSamples(accessor, RATE, channels, first * STEP / RATE, block * STEP, buffer)
    local samples = got > 0 and buffer.table() or nil
    for k = 0, math.min(block, steps - first) - 1 do
      local high = 0
      if samples then
        for i = k * STEP * channels + 1, (k + 1) * STEP * channels do
          local v = samples[i]
          if v < 0 then v = -v end
          if v > high then high = v end
        end
      end
      levels[#levels + 1] = high
      if high > loudest then loudest = high end
    end
  end
  R.DestroyAudioAccessor(accessor)
  return levels, loudest
end

-- Finds { start, stop } of every sound in a group of items, on the session's clock. Items that lie over each
-- other, such as two microphones, are heard together so that they are cut in the same places.
-- o: below (dB under the loudest point), gap, shortest, before, after (seconds)
function I.sounds(group, o)
  local spans = {}
  for _, e in ipairs(group) do
    local levels, loudest = I.levels(e.item)
    if levels and loudest > 0.0001 then
      local floor, from = loudest * db(-o.below), nil
      for i = 1, #levels + 1 do
        local on = levels[i] and levels[i] >= floor
        if on and not from then from = i - 1
        elseif not on and from then
          spans[#spans + 1] = { start = e.start + from * STEP / RATE, stop = e.start + (i - 1) * STEP / RATE }
          from = nil
        end
      end
    end
  end
  table.sort(spans, function(a, b) return a.start < b.start end)
  local joined = {}
  for _, x in ipairs(spans) do
    local last = joined[#joined]
    if last and x.start - last.stop < o.gap then last.stop = math.max(last.stop, x.stop)
    else joined[#joined + 1] = x end
  end
  local out = {}
  for _, x in ipairs(joined) do
    if x.stop - x.start >= o.shortest then
      local previous = out[#out]
      x.start = math.max(group.start, x.start - o.before, previous and previous.stop or 0)
      x.stop = math.min(group.stop, x.stop + o.after)
      out[#out + 1] = x
    end
  end
  return out
end

-- Keeps only the spans of an item and fades their edges. Returns the pieces.
function I.keep(e, spans, fade_in, fade_out)
  local pieces, rest = {}, e.item
  for _, x in ipairs(spans) do
    local start, stop = math.max(x.start, e.start), math.min(x.stop, e.stop)
    if rest and stop - start > 0.001 then
      if start > get(rest, "D_POSITION") + 1e-6 then
        local right = R.SplitMediaItem(rest, start)
        if right then R.DeleteTrackMediaItem(e.track, rest) rest = right end
      end
      local piece = rest
      rest = stop < e.stop - 1e-6 and R.SplitMediaItem(piece, stop) or nil
      local length = get(piece, "D_LENGTH")
      set(piece, "D_FADEINLEN", math.min(fade_in, length / 2))
      set(piece, "D_FADEOUTLEN", math.min(fade_out, length / 2))
      pieces[#pieces + 1] = piece
    end
  end
  if rest then R.DeleteTrackMediaItem(e.track, rest) end
  return pieces
end

-- ---------------------------------------------------------------- loops, levels and places

-- Swaps the two halves and crossfades them in the middle. The end then runs into the start without a seam,
-- because those two points were neighbours in the recording. Returns the new end.
function I.loop(group, fade)
  local half = (group.stop - group.start) / 2
  fade = math.min(fade, half / 2)
  local middle = group.start + half
  for _, e in ipairs(group) do
    local first, second
    if e.stop <= middle + 1e-6 then first = e.item
    elseif e.start >= middle - 1e-6 then second = e.item
    else
      first, second = e.item, R.SplitMediaItem(e.item, middle)
      if second then
        for _, cut in ipairs({ { first, "OUT" }, { second, "IN" } }) do
          set(cut[1], "D_FADE" .. cut[2] .. "LEN", 0)
          set(cut[1], "D_FADE" .. cut[2] .. "LEN_AUTO", 0)
        end
      end
    end
    for _, item in pairs({ a = first, b = second }) do
      set(item, "B_LOOPSRC", 0)
      set(item, "I_MIXFLAG", 1)
    end
    -- "Fast start" fades on both sides keep the level about even when two different sounds cross.
    if first then
      set(first, "D_POSITION", get(first, "D_POSITION") + half - fade)
      if e.start < group.start + 1e-4 then
        set(first, "D_FADEINLEN", fade)
        set(first, "D_FADEINLEN_AUTO", 0)
        set(first, "C_FADEINSHAPE", 1)
      end
    end
    if second then
      set(second, "D_POSITION", get(second, "D_POSITION") - half)
      if e.stop > group.stop - 1e-4 then
        set(second, "D_FADEOUTLEN", fade)
        set(second, "D_FADEOUTLEN_AUTO", 0)
        set(second, "C_FADEOUTSHAPE", 1)
      end
    end
  end
  return group.stop - fade
end

-- The region around one group of items and no other, or nil.
function I.region_of(regions, groups, g)
  for _, r in ipairs(regions) do
    if r.start <= g.start + 0.05 and r.stop >= g.stop - 0.05 then
      local alone = true
      for _, other in ipairs(groups) do if other ~= g and other.start < r.stop and other.stop > r.start then alone = false end end
      if alone then return r end
    end
  end
end

-- Loudness of the part of the file that the item plays, before its volume. Returns dB and the highest safe gain.
function I.loudness(e, short)
  local take = R.GetActiveTake(e.item)
  if not take or R.TakeIsMIDI(take) then return end
  local from = math.max(0, tget(take, "D_STARTOFFS"))
  local to = from + (e.stop - e.start) * tget(take, "D_PLAYRATE")
  local source = R.GetMediaItemTake_Source(take)
  local gain = R.CalculateNormalization(source, short and 1 or 4, -20, from, to) -- 1 RMS, 4 loudest 400 ms
  local top = R.CalculateNormalization(source, 3, -1, from, to)
  if not (gain > 1e-6 and gain < 1e5) or gain == 1 then return end -- Exactly 1 is what silence gives.
  return -20 - 20 * math.log(gain, 10), top, take
end

-- Moves sounds so that there is the same gap after each. Regions around them, with their loop and exit markers, come along.
function I.space(proj, list, gap)
  local regions, markers = M.marks(proj)
  local all = {}
  for _, e in ipairs(list) do all[#all + 1] = e end
  for _, r in ipairs(regions) do
    for _, e in ipairs(list) do
      if e.start < r.stop - 1e-4 and e.stop > r.start + 1e-4 then all[#all + 1] = { region = r, start = r.start, stop = r.stop } break end
    end
  end
  -- Regions that only touch stay two sounds.
  table.sort(all, function(a, b) return a.start < b.start end)
  local groups = {}
  for _, e in ipairs(all) do
    local g = groups[#groups]
    if g and e.start < g.stop - 1e-4 then g[#g + 1] = e g.stop = math.max(g.stop, e.stop)
    else groups[#groups + 1] = { start = e.start, stop = e.stop, e } end
  end
  local at = groups[1].start
  for _, g in ipairs(groups) do
    local shift = at - g.start
    for _, e in ipairs(g) do
      if e.item then set(e.item, "D_POSITION", e.start + shift)
      else
        M.move_region(proj, e.region, e.start + shift, e.stop + shift)
        for _, m in ipairs(markers) do
          if not m.moved and m.start >= e.start - 1e-6 and m.start < e.stop - 1e-6 then m.moved = true M.move_marker(proj, m, m.start + shift) end
        end
      end
    end
    at = g.stop + shift + gap
  end
  return #groups
end

function I.match(list, target)
  local short, found = false, {}
  for _, e in ipairs(list) do if e.stop - e.start < 0.4 then short = true end end
  for _, e in ipairs(list) do
    local level, top, take = I.loudness(e, short)
    if level then found[#found + 1] = { level = level, top = top, take = take, item = e.item } end
  end
  if #found == 0 then return 0, 0 end
  if not target then
    local sorted = {}
    for i, f in ipairs(found) do sorted[i] = f.level + 20 * math.log(math.max(1e-6, math.abs(tget(f.take, "D_VOL")) * get(f.item, "D_VOL")), 10) end
    table.sort(sorted)
    target = sorted[math.floor((#sorted + 1) / 2)]
  end
  local held = 0
  for _, f in ipairs(found) do
    local gain = db(target - f.level)
    if gain > f.top then gain = f.top held = held + 1 end
    local flipped = tget(f.take, "D_VOL") < 0 and -1 or 1
    tset(f.take, "D_VOL", flipped * gain / math.max(1e-6, get(f.item, "D_VOL")))
  end
  return #found, held, target, short
end

return I
end
