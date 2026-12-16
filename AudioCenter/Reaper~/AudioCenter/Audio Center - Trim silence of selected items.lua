-- @noindex
-- Cuts the silence before and after each sound and adds short fades against clicks. Regions around it follow.
local folder = debug.getinfo(1, "S").source:match("@(.*[/\\])")
local M = dofile(folder .. "audiocenter_core.lua")
local I = dofile(folder .. "audiocenter_items.lua")(M)
local R, proj = reaper, M.project()
local list = I.audio(I.selected(proj))
if #list == 0 then return M.say("Select the items to trim first.") end
local ok, values = R.GetUserInputs("Trim silence", 5,
  "Silence is below loudest by dB,Keep before ms,Keep after ms,Fade in ms,Fade out ms,extrawidth=80", "55,2,40,2,30")
if not ok then return end
local p = M.split(values, ",")
local function number(i, default) return math.max(0, tonumber(p[i]) or default) end
local options = { below = number(1, 55), gap = math.huge, shortest = 0, before = number(2, 2) / 1000, after = number(3, 40) / 1000 }
local cut, pieces = 0, {}
I.edit("trim silence", function()
  local groups, regions = I.groups(list), (M.marks(proj))
  for _, g in ipairs(groups) do
    local span = I.sounds(g, options)[1]
    if span then
      local region = I.region_of(regions, groups, g)
      for _, e in ipairs(g) do for _, piece in ipairs(I.keep(e, { span }, number(4, 2) / 1000, number(5, 30) / 1000)) do pieces[#pieces + 1] = piece end end
      if region then M.move_region(proj, region, span.start, span.stop) end
      cut = cut + (g.stop - g.start) - (span.stop - span.start)
    else for _, e in ipairs(g) do pieces[#pieces + 1] = e.item end end
  end
  I.select_only(proj, pieces)
end)
M.tip(string.format("%.2f seconds of silence removed", cut))
