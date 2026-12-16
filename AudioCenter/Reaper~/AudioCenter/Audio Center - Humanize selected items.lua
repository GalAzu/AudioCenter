-- @noindex
-- Opens the window that gives items small random changes in level, pitch, timing and more.
local folder = debug.getinfo(1, "S").source:match("@(.*[/\\])")
dofile(folder .. "audiocenter_humanize.lua")(folder)
