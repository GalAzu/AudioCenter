-- @noindex
-- Lets Unity open sessions here and ask for sounds. Light: it looks for a request twice a second.
local folder = debug.getinfo(1, "S").source:match("@(.*[/\\])")
local M = dofile(folder .. "audiocenter_core.lua")
M.register(folder)
local _, file = reaper.get_action_context()
local by_hand = file and file:match("Listen for Unity%.lua$")
if by_hand then
  reaper.set_action_options(1 | 4)
  reaper.atexit(function() reaper.set_action_options(8) end)
  M.offer_startup(folder .. "Audio Center - Listen for Unity.lua")
end
M.listen(not by_hand)
