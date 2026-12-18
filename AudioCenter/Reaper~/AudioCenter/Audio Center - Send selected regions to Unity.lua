-- @noindex
-- Renders the selected regions, the regions in the time selection, or the one under the cursor.
local folder = debug.getinfo(1, "S").source:match("@(.*[/\\])")
local M = dofile(folder .. "audiocenter_core.lua")
reaper.set_action_options(2) -- Pressed twice: say so quietly, without REAPER's question about running scripts.
M.send_action("selected")
