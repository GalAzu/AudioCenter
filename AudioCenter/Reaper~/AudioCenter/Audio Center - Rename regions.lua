-- @noindex
-- Finds and replaces text in region names, adds text around them and numbers them.
local folder = debug.getinfo(1, "S").source:match("@(.*[/\\])")
local M = dofile(folder .. "audiocenter_core.lua")
local R, proj = reaper, M.project()
local regions = M.selected_regions(proj)
if #regions == 0 then return M.say("Select the regions first, or make a time selection around them.") end
local ok, values = R.GetUserInputs("Rename " .. #regions .. (#regions == 1 and " region" or " regions"), 4,
  "Find,Replace with,Add before,Add after,extrawidth=160", ",,,")
if not ok then return end
local p = M.split(values, ",")
local find, replace, before, after = p[1] or "", p[2] or "", p[3] or "", p[4] or ""
local changed = 0
R.Undo_BeginBlock()
for _, r in ipairs(regions) do
  local name, layer = M.split_layer(r.name)
  -- The number and the layer stay last, because Unity reads them there.
  local base = M.base_name(name)
  local number = name:sub(#base + 1)
  if find ~= "" then
    local plain, with = find:gsub("%p", "%%%0"), replace:gsub("%%", "%%%%")
    base = base:gsub(plain, with)
    layer = layer:gsub(plain, with)
  end
  local new = before .. base .. after .. number .. (layer ~= "" and "@" .. layer or "")
  if new ~= r.name and new:match("%S") then M.rename_region(proj, r, new) changed = changed + 1 end
end
R.Undo_EndBlock("Audio Center: rename regions", -1)
R.UpdateArrange()
M.tip(changed .. (changed == 1 and " region" or " regions") .. " renamed")
