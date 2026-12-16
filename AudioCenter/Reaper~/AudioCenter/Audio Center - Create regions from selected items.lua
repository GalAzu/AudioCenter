-- @noindex
-- Items that touch or overlap, on any track, become one region.
local folder = debug.getinfo(1, "S").source:match("@(.*[/\\])")
local M = dofile(folder .. "audiocenter_core.lua")
local R, proj = reaper, M.project()
local list = {}
for i = 0, R.CountSelectedMediaItems(proj) - 1 do
  local item = R.GetSelectedMediaItem(proj, i)
  local at = R.GetMediaItemInfo_Value(item, "D_POSITION")
  list[#list + 1] = { item = item, start = at, stop = at + R.GetMediaItemInfo_Value(item, "D_LENGTH") }
end
if #list == 0 then return M.say("Select the items first.") end
local groups = M.group_items(list)

local take = R.GetActiveTake(list[1].item)
local guess = take and M.base_name((R.GetTakeName(take):gsub("%.%w+$", ""))) or M.track_name(R.GetMediaItemTrack(list[1].item))
local ok, name = R.GetUserInputs("Create " .. #groups .. (#groups == 1 and " region" or " regions"), 1, "Name,extrawidth=180", guess)
if not ok or name:match("^%s*$") then return end
local taken = {}
for _, r in ipairs((M.marks(proj))) do taken[r.name:lower()] = true end
R.Undo_BeginBlock()
local n = 0
for _, g in ipairs(groups) do
  local full = name
  if #groups > 1 or taken[name:lower()] then
    repeat n = n + 1 full = string.format("%s_%02d", name, n) until not taken[full:lower()]
  end
  taken[full:lower()] = true
  M.add_region(proj, g.start, g.stop, full)
end
R.Undo_EndBlock("Audio Center: create regions from items", -1)
R.UpdateArrange()
