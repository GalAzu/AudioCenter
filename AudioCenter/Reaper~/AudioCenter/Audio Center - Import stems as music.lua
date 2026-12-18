-- @noindex
-- Stems from Cubase or any other DAW become one piece of music, ready to send: a track for each layer,
-- one region that ends on a bar, and the intro and exit cues. Import the same piece again to replace its audio.
local folder = debug.getinfo(1, "S").source:match("@(.*[/\\])")
local M = dofile(folder .. "audiocenter_core.lua")
local R, proj = reaper, M.project()

local ok, file = R.GetUserFileNameForRead("", "Pick one stem. Every audio file in its folder comes in.", "wav")
if not ok or file == "" then return end
local stems = M.read_stems(file:match("^(.*)[/\\]") or file)
if #stems.layers == 0 then return M.say("There is no audio file in that folder.") end

local name = M.kind_of(stems.piece) == "music" and stems.piece or "mus_" .. stems.piece
local existing
for _, r in ipairs((M.marks(proj))) do if r.name:lower() == name:lower() then existing = r end end
local num, denom, tempo = R.TimeMap_GetTimeSigAtTime(proj, existing and existing.start + 1e-6 or R.GetProjectLength(proj))
local list = {}
for _, s in ipairs(stems.layers) do list[#list + 1] = s.layer ~= "" and s.layer or "one file" end
local title = #stems.layers .. (#stems.layers == 1 and " file: " or " stems: ") .. table.concat(list, ", ")
if #title > 70 then title = title:sub(1, 67) .. "..." end

local done, csv = R.GetUserInputs(title, 5,
  "Name,Tempo (bpm),Time signature,Intro bars (0 = none),Exit cue every N bars (0 = none),extrawidth=120",
  string.format("%s,%s,%d/%d,0,0", name, string.format("%g", stems.bpm or tempo), num, denom))
if not done then return end
local f = {}
for v in (csv .. ","):gmatch("([^,]*),") do f[#f + 1] = v:match("^%s*(.-)%s*$") end
local options = { name = f[1], bpm = tonumber(f[2]), intro = tonumber(f[4]) or 0, every = tonumber(f[5]) or 0 }
options.num, options.denom = (f[3] or ""):match("^(%d+)%s*/%s*(%d+)$")
options.num, options.denom = tonumber(options.num), tonumber(options.denom)
options.name = options.name:gsub("%s+", "_")
if options.name == "" then return M.say("Give the piece a name.") end
if M.kind_of(options.name) ~= "music" then options.name = "mus_" .. options.name end
if not options.bpm or options.bpm < 20 or options.bpm > 400 then return M.say("Tempo should be a number of beats a minute, like 120.") end
if not options.num or options.num < 1 or options.num > 32 or not ({ [2] = 1, [4] = 1, [8] = 1, [16] = 1 })[options.denom] then
  return M.say("Time signature should look like 4/4, 3/4 or 6/8.")
end

for _, r in ipairs((M.marks(proj))) do
  if r.name:lower() == options.name:lower()
    and not M.ask("\"" .. r.name .. "\" is already in this session.\n\nReplace its audio with these stems? It stays where it is, with its markers.") then
    return
  end
end

R.Undo_BeginBlock()
local result, err = M.import_stems(proj, stems, options)
R.Undo_EndBlock("Audio Center: import stems as music", -1)
R.UpdateArrange()
if not result then return M.say(err) end
R.SetEditCurPos(result.start, true, false)
local line = string.format("%s: %d %s, %d %s at %g bpm.", options.name, result.layers, result.layers == 1 and "file" or "layers",
  result.bars, result.bars == 1 and "bar" or "bars", options.bpm)
if #result.notes > 0 then M.say(line .. "\n\n" .. table.concat(result.notes, "\n\n")) else M.tip(line .. " Ready to send.") end
