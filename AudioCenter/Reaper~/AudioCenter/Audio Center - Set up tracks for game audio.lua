-- @noindex
-- Adds tracks that match the buses in Unity, with an example music region. Nothing in the session is changed.
local folder = debug.getinfo(1, "S").source:match("@(.*[/\\])")
local M = dofile(folder .. "audiocenter_core.lua")
local R, proj = reaper, M.project()
if not M.ask("Add tracks for Effects, UI, Dialogue and Ambience, and a Music folder with @drums, @bass and @melody?\n\nEach @ track becomes one layer in Unity. Existing tracks stay as they are.") then return end
R.Undo_BeginBlock()
R.PreventUIRefresh(1)
M.add_track(proj, "Effects", 237, 117, 84)
M.add_track(proj, "UI", 173, 135, 209)
M.add_track(proj, "Dialogue", 232, 184, 79)
M.add_track(proj, "Ambience", 117, 176, 107)
M.add_track(proj, "Music", 92, 168, 184, 1)
M.add_track(proj, "@drums", 92, 168, 184)
M.add_track(proj, "@bass", 92, 168, 184)
M.add_track(proj, "@melody", 92, 168, 184, -1)
local regions = (M.marks(proj))
if #regions == 0 then
  local beats = R.TimeMap_GetTimeSigAtTime(proj, 0)
  local bar = 60 / R.TimeMap_GetDividedBpmAtTime(0) * beats
  M.add_region(proj, 0, bar * 8, "mus_example")
end
R.PreventUIRefresh(-1)
R.Undo_EndBlock("Audio Center: set up tracks", -1)
R.TrackList_AdjustWindows(false)
R.UpdateArrange()
