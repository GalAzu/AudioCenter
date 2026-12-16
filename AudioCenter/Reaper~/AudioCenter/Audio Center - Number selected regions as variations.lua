-- @noindex
-- door, door, door becomes door_01, door_02, door_03, which Unity turns into one sound.
local folder = debug.getinfo(1, "S").source:match("@(.*[/\\])")
local M = dofile(folder .. "audiocenter_core.lua")
local R, proj = reaper, M.project()
local regions = M.selected_regions(proj)
if #regions == 0 then return M.say("Select the regions first, or make a time selection around them.") end
local ok, values = R.GetUserInputs("Number " .. #regions .. " variations", 2, "Name,Start at,extrawidth=180", M.base_name(regions[1].name) .. ",1")
if not ok then return end
local name, first = values:match("^(.*),%s*(%d+)%s*$")
if not name or name:match("^%s*$") then return end
R.Undo_BeginBlock()
for i, r in ipairs(regions) do M.rename_region(proj, r, string.format("%s_%02d", name, tonumber(first) + i - 1)) end
R.Undo_EndBlock("Audio Center: number variations", -1)
R.UpdateArrange()
