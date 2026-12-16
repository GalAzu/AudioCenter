-- @noindex
-- Renders every region that is new or changed since the last time, and hands it to Unity.
local folder = debug.getinfo(1, "S").source:match("@(.*[/\\])")
local M = dofile(folder .. "audiocenter_core.lua")
M.send_action("changed")
