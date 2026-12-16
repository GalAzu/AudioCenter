-- @noindex
-- A good moment for the music to change. Put as many as you like in a music region.
local folder = debug.getinfo(1, "S").source:match("@(.*[/\\])")
local M = dofile(folder .. "audiocenter_core.lua")
local R, proj = reaper, M.project()
local at = R.GetCursorPosition()
local inside
for _, r in ipairs((M.marks(proj))) do if at >= r.start - 1e-6 and at < r.stop then inside = r end end
if not inside then return M.say("Put the cursor inside a music region first.") end
R.Undo_BeginBlock()
R.AddProjectMarker2(proj, false, at, 0, "exit", -1, R.ColorToNative(240, 190, 80) | 0x1000000)
R.Undo_EndBlock("Audio Center: add exit marker", -1)
if inside.kind ~= "music" then M.say("\"" .. inside.name .. "\" is not read as music. Start its name with \"mus_\" so Unity uses this marker.") end
