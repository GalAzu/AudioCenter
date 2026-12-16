-- @noindex
-- Renders every region again.
local folder = debug.getinfo(1, "S").source:match("@(.*[/\\])")
local M = dofile(folder .. "audiocenter_core.lua")
M.send_action("all")
