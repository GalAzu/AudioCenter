-- @noindex
-- Makes each selected sound repeat without a seam: the end runs into the start, and a crossfade hides the join.
local folder = debug.getinfo(1, "S").source:match("@(.*[/\\])")
local M = dofile(folder .. "audiocenter_core.lua")
local I = dofile(folder .. "audiocenter_items.lua")(M)
local R, proj = reaper, M.project()
local list = I.audio(I.selected(proj))
if #list == 0 then return M.say("Select the ambience or texture to loop first.") end
local groups = I.groups(list)
local shortest = math.huge
for _, g in ipairs(groups) do shortest = math.min(shortest, g.stop - g.start) end
local ok, value = R.GetUserInputs("Make seamless loop", 1, "Crossfade in seconds,extrawidth=60", string.format("%.2f", math.min(1, shortest / 6)))
local fade = ok and tonumber(value)
if not ok then return end
if not fade or fade <= 0 then return M.say("Type the crossfade in seconds, such as 0.5.") end
I.edit("make seamless loop", function()
  local regions, name = (M.marks(proj)), I.name_of(proj, list)
  if M.kind_of(name) ~= "ambience" and M.kind_of(name) ~= "music" then name = name .. "_loop" end
  local new = {}
  for _, g in ipairs(groups) do
    local region = I.region_of(regions, groups, g)
    local stop = I.loop(g, fade)
    if region then M.move_region(proj, region, g.start, stop) else new[#new + 1] = { start = g.start, stop = stop } end
  end
  if #new > 0 then I.add_regions(proj, new, name) end
end)
M.tip("Turn on repeat and play the region to hear the loop")
