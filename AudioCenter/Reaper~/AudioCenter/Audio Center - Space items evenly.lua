-- @noindex
-- Puts the same gap after every selected sound. Regions and their loop and exit markers move along.
local folder = debug.getinfo(1, "S").source:match("@(.*[/\\])")
local M = dofile(folder .. "audiocenter_core.lua")
local I = dofile(folder .. "audiocenter_items.lua")(M)
local R, proj = reaper, M.project()
local list = I.selected(proj)
if #list == 0 then return M.say("Select the items first.") end
local ok, value = R.GetUserInputs("Space items evenly", 1, "Gap in seconds,extrawidth=60", "1")
local gap = ok and tonumber(value)
if not ok then return end
if not gap or gap < 0 then return M.say("Type the gap in seconds, such as 1.") end
local count = 0
I.edit("space items evenly", function() count = I.space(proj, list, gap) end)
M.tip(count .. (count == 1 and " sound" or " sounds") .. " in a row")
