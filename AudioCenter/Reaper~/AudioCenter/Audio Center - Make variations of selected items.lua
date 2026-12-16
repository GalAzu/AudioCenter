-- @noindex
-- Opens the same window as Humanize, which also makes numbered variations and scattered copies.
local folder = debug.getinfo(1, "S").source:match("@(.*[/\\])")
dofile(folder .. "audiocenter_humanize.lua")(folder)
