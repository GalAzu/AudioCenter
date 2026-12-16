-- @noindex
-- Brings the selected items to one loudness with their take volume. The audio files stay as they are.
local folder = debug.getinfo(1, "S").source:match("@(.*[/\\])")
local M = dofile(folder .. "audiocenter_core.lua")
local I = dofile(folder .. "audiocenter_items.lua")(M)
local R, proj = reaper, M.project()
local list = I.audio(I.selected(proj))
if #list == 0 then return M.say("Select the items first.") end
local ok, value = R.GetUserInputs("Match loudness", 1, "LUFS (empty: match each other),extrawidth=60", "")
if not ok then return end
local target = tonumber(value)
if not target and value:match("%S") then return M.say("Type a loudness such as -18, or leave it empty.") end
if target and target > 0 then target = -target end
local count, held, level, short
I.edit("match loudness", function() count, held, level, short = I.match(list, target) end)
if not count then return end
if count == 0 then return M.tip("These items are silent") end
M.tip(string.format("%d items at %.1f %s%s", count, level, short and "dB RMS, because some are too short for LUFS" or "LUFS",
  held > 0 and ". " .. held .. " stayed quieter so they do not clip" or ""))
