-- @noindex
-- Lists names, lengths and markers that would cause trouble in Unity.
local folder = debug.getinfo(1, "S").source:match("@(.*[/\\])")
local M = dofile(folder .. "audiocenter_core.lua")
local R, proj = reaper, M.project()
local regions = (M.marks(proj))
if #regions == 0 then return M.say("This session has no regions yet.") end
local cache, lines = M.new_cache(proj), {}
if R.AnyTrackSolo(proj) then lines[1] = "A track is soloed, so only that track would be heard in Unity." end
for _, r in ipairs(regions) do
  for _, text in ipairs(M.problems(proj, r, regions, cache)) do
    lines[#lines + 1] = R.format_timestr(r.start, "") .. "   \"" .. r.name .. "\" " .. text
  end
end
if #lines == 0 then return M.say(#regions .. " regions checked. Nothing to fix.") end
R.ShowConsoleMsg("\nAudio Center found " .. #lines .. " to look at:\n\n" .. table.concat(lines, "\n") .. "\n")
