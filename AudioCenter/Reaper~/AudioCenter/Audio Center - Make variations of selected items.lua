-- @noindex
-- Copies the selected items several times with small random changes and puts a numbered region around each copy.
-- If an item has several takes, each copy uses the next take.
local folder = debug.getinfo(1, "S").source:match("@(.*[/\\])")
local M = dofile(folder .. "audiocenter_core.lua")
local R, proj = reaper, M.project()
local list = {}
for i = 0, R.CountSelectedMediaItems(proj) - 1 do
  local item = R.GetSelectedMediaItem(proj, i)
  local at = R.GetMediaItemInfo_Value(item, "D_POSITION")
  list[#list + 1] = { item = item, track = R.GetMediaItemTrack(item), start = at, stop = at + R.GetMediaItemInfo_Value(item, "D_LENGTH") }
end
if #list == 0 then return M.say("Select the items that make up one sound first.") end
local from, to = math.huge, 0
for _, e in ipairs(list) do from, to = math.min(from, e.start), math.max(to, e.stop) end

local take = R.GetActiveTake(list[1].item)
local guess = take and M.base_name((R.GetTakeName(take):gsub("%.%w+$", ""))) or "sound"
for _, r in ipairs((M.marks(proj))) do if math.abs(r.start - from) < 0.05 then guess = M.base_name(r.name) end end
local ok, values = R.GetUserInputs("Make variations", 5,
  "Name,How many in total,Pitch +/- semitones,Volume +/- dB,Timing +/- ms,extrawidth=140", guess .. ",5,1,1.5,10")
if not ok then return end
local p = M.split(values, ",")
local name, total = p[1], math.floor(tonumber(p[2]) or 0)
local pitch, volume, timing = tonumber(p[3]) or 0, tonumber(p[4]) or 0, (tonumber(p[5]) or 0) / 1000
if name == "" or total < 2 or total > 64 then return M.say("Choose a name and between 2 and 64 variations.") end

local function spread(range) return (math.random() * 2 - 1) * range end
R.Undo_BeginBlock()
R.PreventUIRefresh(1)
local original
for _, r in ipairs((M.marks(proj))) do
  if math.abs(r.start - from) < 0.05 and math.abs(r.stop - to) < 0.5 then original = r end
end
if original then M.rename_region(proj, original, name .. "_01") else M.add_region(proj, from, to, name .. "_01") end
local length = math.max(to - from, original and original.stop - original.start or 0)
local at = M.end_of_work(proj) + 1
for n = 2, total do
  local last = at + length
  for _, e in ipairs(list) do
    local _, chunk = R.GetItemStateChunk(e.item, "", false)
    -- Every copy needs its own identity.
    chunk = chunk:gsub("{%x+%-%x+%-%x+%-%x+%-%x+}", function() return R.genGuid("") end)
    local copy = R.AddMediaItemToTrack(e.track)
    R.SetItemStateChunk(copy, chunk, false)
    local shift = #list > 1 and math.max(0, e.start - from + spread(timing)) or 0
    R.SetMediaItemInfo_Value(copy, "D_POSITION", at + shift)
    R.SetMediaItemInfo_Value(copy, "B_UISEL", 0)
    local takes = R.GetMediaItemNumTakes(copy)
    if takes > 1 then
      local next_take = R.GetMediaItemTake(copy, (math.floor(R.GetMediaItemInfo_Value(copy, "I_CURTAKE")) + n - 1) % takes)
      if next_take then R.SetActiveTake(next_take) end
    end
    local active = R.GetActiveTake(copy)
    if active then
      R.SetMediaItemTakeInfo_Value(active, "D_PITCH", R.GetMediaItemTakeInfo_Value(active, "D_PITCH") + spread(pitch))
      R.SetMediaItemTakeInfo_Value(active, "D_VOL", R.GetMediaItemTakeInfo_Value(active, "D_VOL") * 10 ^ (spread(volume) / 20))
    end
    last = math.max(last, at + shift + e.stop - e.start)
  end
  M.add_region(proj, at, last, string.format("%s_%02d", name, n))
  at = last + 1
end
R.PreventUIRefresh(-1)
R.Undo_EndBlock("Audio Center: make variations", -1)
R.UpdateArrange()
M.tip((total - 1) .. " variations added at the end of the session")
