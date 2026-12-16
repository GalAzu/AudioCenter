-- @noindex
-- Cuts a long recording at its silences, throws the silence away and gives every sound a numbered region.
local folder = debug.getinfo(1, "S").source:match("@(.*[/\\])")
local M = dofile(folder .. "audiocenter_core.lua")
local I = dofile(folder .. "audiocenter_items.lua")(M)
local R, proj = reaper, M.project()
local list = I.audio(I.selected(proj))
if #list == 0 then return M.say("Select the recordings to split first.") end
local ok, values = R.GetUserInputs("Split recording into sounds", 6,
  "Region name (empty: none),Silence is below loudest by dB,Shortest silence ms,Shortest sound ms,Keep before ms,Keep after ms,extrawidth=140",
  I.name_of(proj, list) .. ",40,150,30,5,80")
if not ok then return end
local p = M.split(values, ",")
local function number(i, default) return math.max(0, tonumber(p[i]) or default) end
local options = { below = number(2, 40), gap = number(3, 150) / 1000, shortest = number(4, 30) / 1000, before = number(5, 5) / 1000, after = number(6, 80) / 1000 }
local found, pieces = {}, {}
I.edit("split recording into sounds", function()
  for _, g in ipairs(I.groups(list)) do
    local spans = I.sounds(g, options)
    if #spans > 0 then
      for _, e in ipairs(g) do for _, piece in ipairs(I.keep(e, spans, 0.002, 0.02)) do pieces[#pieces + 1] = piece end end
      for _, s in ipairs(spans) do found[#found + 1] = s end
    end
  end
  I.select_only(proj, pieces)
  local name = (p[1] or ""):match("^%s*(.-)%s*$")
  if name ~= "" and #found > 0 then I.add_regions(proj, found, name) end
end)
M.tip(#found == 0 and "No sound found in these items" or #found .. (#found == 1 and " sound found" or " sounds found"))
