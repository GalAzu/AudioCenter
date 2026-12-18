-- @noindex
-- Renders every region that is new or changed since the last time, and hands it to Unity.
local folder = debug.getinfo(1, "S").source:match("@(.*[/\\])")
local M = dofile(folder .. "audiocenter_core.lua")
reaper.set_action_options(2) -- Pressed twice: say so quietly, without REAPER's question about running scripts.
M.send_action("changed")
