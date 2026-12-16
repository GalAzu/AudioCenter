-- @noindex
-- Items that touch or overlap, on any track, become one region.
local folder = debug.getinfo(1, "S").source:match("@(.*[/\\])")
local M = dofile(folder .. "audiocenter_core.lua")
local I = dofile(folder .. "audiocenter_items.lua")(M)
local R, proj = reaper, M.project()
local list = I.selected(proj)
if #list == 0 then return M.say("Select the items first.") end
local groups = I.groups(list)
local ok, name = R.GetUserInputs("Create " .. #groups .. (#groups == 1 and " region" or " regions"), 1, "Name,extrawidth=180", I.name_of(proj, list))
if not ok or name:match("^%s*$") then return end
I.edit("create regions from items", function() I.add_regions(proj, groups, name) end)
