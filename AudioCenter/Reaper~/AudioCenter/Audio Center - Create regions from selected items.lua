-- @noindex
-- Items that touch or overlap, on any track, become one region.
local folder = debug.getinfo(1, "S").source:match("@(.*[/\\])")
local M = dofile(folder .. "audiocenter_core.lua")
local R, proj = reaper, M.project()

local items = {}
for i = 0, R.CountSelectedMediaItems(proj) - 1 do
  local item = R.GetSelectedMediaItem(proj, i)
  local start = R.GetMediaItemInfo_Value(item, "D_POSITION")
  items[#items + 1] = { item = item, start = start, stop = start + R.GetMediaItemInfo_Value(item, "D_LENGTH") }
end
if #items == 0 then return M.say("Select the items first.") end
table.sort(items, function(a, b) return a.start < b.start end)

local spans, taken, suggestion = {}, {}, nil
for _, e in ipairs(items) do
  local last = spans[#spans]
  if last and e.start <= last.stop + 1e-4 then last.stop = math.max(last.stop, e.stop)
  else spans[#spans + 1] = { start = e.start, stop = e.stop } end
end
for _, r in ipairs((M.marks(proj))) do
  taken[r.name:lower()] = true
  if not suggestion and r.name ~= "" and math.abs(r.start - items[1].start) < 0.05 then suggestion = M.base_name(r.name) end
end
if not suggestion then
  local take = R.GetActiveTake(items[1].item)
  suggestion = take and M.base_name((R.GetTakeName(take):gsub("%.%w+$", ""))) or ""
end

local ok, name = R.GetUserInputs("Create " .. #spans .. (#spans == 1 and " region" or " regions"), 1, "Name,extrawidth=180",
  suggestion ~= "" and suggestion or "sound")
if not ok or name:match("^%s*$") then return end
-- Numbers, when there are several or when the name is taken.
local numbered, n = #spans > 1 or taken[name:lower()], 0
R.Undo_BeginBlock()
for _, s in ipairs(spans) do
  local full = name
  if numbered then repeat n = n + 1 full = string.format("%s_%02d", name, n) until not taken[full:lower()] end
  taken[full:lower()] = true
  M.add_region(proj, s.start, s.stop, full)
end
R.Undo_EndBlock("Audio Center: create regions from items", -1)
R.UpdateArrange()
