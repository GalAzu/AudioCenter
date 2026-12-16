-- @noindex
-- Changes which Unity project this session sends to.
local folder = debug.getinfo(1, "S").source:match("@(.*[/\\])")
local M = dofile(folder .. "audiocenter_core.lua")
local proj = M.project()
local path = M.choose_unity(proj, true)
if path then M.tip("This session now sends to " .. path:match("[^/\\]+$")) end
