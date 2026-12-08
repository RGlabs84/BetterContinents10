// Added by Wubarrk on 2026-12-07 for the studio's 9L localization (0.12.0).
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using BepInEx;
using HarmonyLib;

namespace BetterContinents;

// 9L (the studio's localization schema, libs-Tools/IMPLEMENTATIONS/9L-LOCALIZATION.md, "A mod without Jotunn"): every string a player sees that Better Continents
// draws is a "bc_" token in the player's game language. After Njord 2.1.2's Core/NjordLocalization.cs.
//
// Better Continents has no Jotunn, so it does by hand what Jotunn does: a Localization.SetupLanguage postfix writes its words into the game's own dictionary, English
// first and the language on top, so a key a language lacks stays English.
//
// Where a word comes from (later wins, key by key):
//   1. English, compiled in below: always there, so a token can never show as "[bc_...]".
//   2. Translations/<Language>/bettercontinents.json, embedded in the DLL (the English file is the source for translators).
//   3. BepInEx/config/BetterContinents/Translations/<Language>/*.json on the player's machine: fix a word or add a language with no rebuild. A broken file is a
//      warning and is skipped; unknown keys are ignored.
//
// STAYS ENGLISH (9L trap 6 and checklist 1): the log, the console and what the bc commands print, config names and descriptions, the Debug Mode settings window's
// command names and descriptions (they are the commands' own), everything written into a file, and text sent to another machine.
//
// HOW A KEY IS USED. The windows draw with IMGUI every frame, so BcText.L is a dictionary lookup (no Localization.Localize, no LRU churn, and a world or folder name with a
// "$" in it is never read as a token). $1 $2 ... are the values; the code formats numbers as it always did and passes the finished text, so a translator never meets a
// C# format string. A count that changes the sentence is a _one / _many pair (BcText.Count).
//
// TEXT THAT COMES AS ENGLISH (bc_msg_*). Some English text is kept as English where the code compares it, logs it or sends it: the export's phase names, the reasons the
// export gives, a connection error, the "Bake 3 done" lines that reach an admin's screen from the server. Such a sentence is translated at the moment it is shown,
// BcText.Shown(english): the English is looked up in the bc_msg_ keys (exactly, or as a template with $1 holes; the kind words in its holes are looked up too), and what no key knows
// shows as it was.
internal static class BcText
{
  // The English source. Translations/English/bettercontinents.json must say exactly the same (tools/check_translations.py).
  internal static readonly Dictionary<string, string> English = new()
  {
    // the status box (F9) and the lines over the pause menu
    { "bc_status_title", "$1 $2 export" },
    { "bc_status_world", "World: $1 (seed $2)" },
    { "bc_status_world_none", "World: -" },
    { "bc_status_exporting", "Exporting: $1 $2% (overall $3%)" },
    { "bc_status_idle_cancelled", "Status: Idle (the last export was cancelled)" },
    { "bc_status_idle_failed", "Status: Idle (the last export failed)" },
    { "bc_status_idle", "Status: Idle" },
    { "bc_status_importing", "Importing: $1 $2%" },
    { "bc_status_baking", "Baking: $1" },
    { "bc_status_last", "Last: $1" },
    { "bc_status_error", "Error: $1" },
    { "bc_status_cannot_export", "Cannot export: $1." },
    { "bc_status_you", "You: pixel $1,$2 @ $3" },
    { "bc_status_hint_window", "$1: export, import and baking window" },
    { "bc_status_hint_hud", "$1: hide this box" },
    { "bc_status_hint_sep", ", " },
    { "bc_status_active_hint", "$1: $2 for this world" },
    { "bc_status_enabled", "ENABLED" },
    { "bc_status_disabled", "DISABLED" },

    // the export window (F7): its title, tabs, Close and footer
    { "bc_win_title", "$1 $2 - world export, import and baking" },
    { "bc_win_tab_export", "Export this world" },
    { "bc_win_tab_export_tip", "Writes this world's maps as PNGs into a folder, to edit them or to make a new world from them." },
    { "bc_win_tab_import", "Import an export" },
    { "bc_win_tab_import_tip", "Makes a New World preset from an export folder, or has new worlds read the folder's PNGs." },
    { "bc_win_tab_bake", "Bake buildings" },
    { "bc_win_tab_bake_tip", "Turns the world's placed buildings into baked pieces that cost the game far fewer objects." },
    { "bc_win_close", "Close" },
    { "bc_win_close_tip", "Closes this window. An export or an import that is running goes on." },
    { "bc_win_footer_key", "Esc or $1 closes · drag by any empty part to move" },
    { "bc_win_footer", "Esc closes · drag by any empty part to move" },
    { "bc_win_cancel", "Cancel" },
    { "bc_win_copy_path", "Copy the folder path" },
    { "bc_win_open_folder", "Open the folder" },

    // the Export tab
    { "bc_export_off_here", "World export is off here: $1." },
    { "bc_export_nan_amount", "the Heightmap Amount is not a number" },
    { "bc_export_nan_sea", "the Sea Level is not a number" },
    { "bc_export_nan_heat", "the Heat Scale is not a number" },
    { "bc_export_cannot_start", "Cannot start: $1." },
    { "bc_export_maps_header", "Maps (point at one for what it holds and costs)" },
    { "bc_export_map_heightmap", "Heightmap" },
    { "bc_export_map_heightmap_what", "how high the ground is (16-bit)" },
    { "bc_export_map_heightmap_tip", "heightmap.png: the ground height of every pixel, 16-bit grey, encoded for the Heightmap Amount and Sea Level below." },
    { "bc_export_map_biomes", "Biomes" },
    { "bc_export_map_biomes_what", "which biome is where" },
    { "bc_export_map_biomes_tip", "biomemap.png and biomemap.txt: the biome of every pixel, in Better Continents' biome colours." },
    { "bc_export_map_locations", "Locations" },
    { "bc_export_map_locations_what", "one dot per location" },
    { "bc_export_map_locations_tip", "locationmap.png and .txt: the start temple, bosses, traders and dungeons, one pixel each. Complete only on the machine that runs the world." },
    { "bc_export_map_forest", "Forest" },
    { "bc_export_map_forest_what", "how dense the forest is (16-bit)" },
    { "bc_export_map_forest_tip", "forestmap.png: the forest density, added to the game's own (or exact, below), so trees stand where they stood." },
    { "bc_export_map_heat", "Heat" },
    { "bc_export_map_heat_what", "the Ashlands heat (16-bit)" },
    { "bc_export_map_heat_tip", "heatmap.png: the Ashlands heat along the south, read back with the Heat Scale below. It decides where the Ashlands' weather and lava damage are." },
    { "bc_export_map_cold", "Cold" },
    { "bc_export_map_cold_what", "where the Deep North is (16-bit)" },
    { "bc_export_map_cold_tip", "coldmap.png: the Deep North along the north, read back with Coldmap Scale 10. It decides the Deep North's weather, snow and calm sea. A world's own cold map is copied instead (with Sources)." },
    { "bc_export_map_altbiomes", "Alt biomes" },
    { "bc_export_map_altbiomes_what", "Dark Meadows, Wolf Mountain... as placed" },
    { "bc_export_map_altbiomes_tip", "altbiomemap.png and .txt: every alt biome exactly where the game put it; the new world plants these and no random ones." },
    { "bc_export_map_lava", "Lava" },
    { "bc_export_map_lava_what", "where Ashlands lava is (8-bit)" },
    { "bc_export_map_lava_tip", "lavamap.png: the lava of the Ashlands, so it stays with the terrain whatever seed the new world has." },
    { "bc_export_map_moss", "Moss" },
    { "bc_export_map_moss_what", "the Mistlands ground cover (8-bit)" },
    { "bc_export_map_moss_tip", "mossmap.png: the Mistlands ground cover, so it stays with the terrain whatever seed the new world has." },
    { "bc_export_map_paint", "Paint" },
    { "bc_export_map_paint_what", "the ground paint of every biome (costs space)" },
    { "bc_export_map_paint_tip", "paintmap.png: the ground paint (snow depth and the like) of every pixel. It costs 3 bytes a pixel ($1 MB at this size before compression) in the folder, in the preset and in every world made from it, which every joining player downloads, and it keeps the old paint where you later change the heights. With the same seed and unedited heights the game paints the ground the same without it." },
    { "bc_export_map_sources", "Sources" },
    { "bc_export_map_sources_what", "this world's own Better Continents maps" },
    { "bc_export_map_sources_tip", "sources/: the maps this Better Continents world was made from, as its settings keep them. Its ground colour, vegetation and spawn maps also go into the folder, so the new world keeps them." },
    { "bc_export_map_preset", "New World preset" },
    { "bc_export_map_preset_what", "pick the export in New World at once" },
    { "bc_export_map_preset_tip", "When the maps are written, the preset \"<world> <time>\" is made from the folder (a few seconds). It is not selected: pick it in the New World screen's Better Continents box. After editing the PNGs, the Import tab makes it again." },
    { "bc_export_encoding_header", "Encoding" },
    { "bc_export_size", "Size: $1 px" },
    { "bc_export_field_amount", "Heightmap Amount" },
    { "bc_export_field_sea", "Sea Level" },
    { "bc_export_field_heat", "Heat Scale" },
    { "bc_export_field_info", "Waterline at $1; heights from $2 m to $3 m, in steps of $4 m$5" },
    { "bc_export_fine_end", "." },
    { "bc_export_fine_refined", ", refined to $1 by heightmap-fine.png." },
    { "bc_export_fine_label", "Fine heights:" },
    { "bc_export_fine_auto", "auto" },
    { "bc_export_fine_off", "off" },
    { "bc_export_fine_4", "4 bits" },
    { "bc_export_fine_8", "8 bits" },
    { "bc_export_fine_note", "heightmap-fine.png: more bits of height beside heightmap.png. Auto makes it, with 4 bits, where a step of the heightmap is above 1.5 cm (from a Heightmap Amount of about 5)." },
    { "bc_export_zone_blend", "Heights as the game builds terrain (zone-corner biome blend)" },
    { "bc_export_forest_exact", "Exact forest (Forestmap Multiply 1 / Add 1; harder to paint)" },
    { "bc_export_dropoff_label", "Map edge drop-off:" },
    { "bc_export_dropoff_world", "as the world" },
    { "bc_export_dropoff_on", "on" },
    { "bc_export_dropoff_off", "off" },
    { "bc_export_start", "Start export" },
    { "bc_export_start_tip", "Writes the chosen maps into a new export folder. The game goes on while it runs; Cancel stops it." },
    { "bc_export_defaults", "Defaults" },
    { "bc_export_defaults_tip", "Puts every option back to the configured defaults." },
    { "bc_export_into", "Into $1" },
    { "bc_export_root_unknown", "(unknown: $1)" },
    { "bc_export_running", "Exporting: $1 $2%" },
    { "bc_export_overall", "Overall $1%" },
    { "bc_export_last_header", "Last export" },
    { "bc_export_estimate", "$1 x $1 px = $2 million pixels a map. Before compression a 16-bit map is $3 MB and a colour map $4 MB ($5 MB for these maps; the PNGs are usually much smaller). About $6 MB of memory while it runs" },
    { "bc_export_estimate_nopreset", ", and no preset (see below)" },
    { "bc_export_estimate_preset", ", $1 MB while the preset is made" },
    { "bc_export_estimate_end", "; $1 (a rough guess)." },
    { "bc_export_time_1", "well under a minute" },
    { "bc_export_time_2", "under a minute" },
    { "bc_export_time_3", "a minute or two" },
    { "bc_export_time_4", "a few minutes" },
    { "bc_export_note_download", "$1 px: every player joining a world built from these maps downloads them$2." },
    { "bc_export_note_download_big", " (over 100 MB at this size, and more for noisy maps)" },
    { "bc_export_note_preset_big", "The New World preset is not made at $1 px: it takes about $2 GB more memory to make, many times what the export itself uses. Run bc_import on the folder (the Import tab, or in the main menu, where no world is loaded)." },
    { "bc_export_note_preset", "The New World preset needs about $1 GB while it is made; switch it off here and run bc_import in the main menu if memory is short." },
    { "bc_export_note_altbiome", "Below 2048 px the alt-biome map is only approximate." },
    { "bc_export_note_locations", "On a client the location map holds only the locations the server shows on the map; 'bc_export server' exports the server's own world (admins)." },
    { "bc_export_note_dropoff", "Drop-off off also removes the world edge: no edge push, and the sea goes on for ever." },
    { "bc_export_note_fine", "Fine heights add nothing worth their size at Heightmap Amount $1: one step of heightmap.png is already $2. They help from a Heightmap Amount of about 5, where a step is more than 1.5 cm." },

    // the Import tab
    { "bc_import_header", "Make a world from an export" },
    { "bc_import_intro", "Pick an export and press Make preset: it is built from the PNGs as they are now and selected in the New World screen, so Start, New World and Create make the world. Use as config instead makes every new world read the folder's PNGs as they are when it is created, for when you keep editing them." },
    { "bc_import_none", "No exports yet in $1. Export this world in the other tab first." },
    { "bc_import_label_px", "$1 px" },
    { "bc_import_label_unfinished", "(unfinished)" },
    { "bc_import_label_preset", "(preset made)" },
    { "bc_import_preset_name", "Preset name: \"$1\"$2" },
    { "bc_import_preset_made", " (made already; Make preset makes it again)" },
    { "bc_import_make_preset", "Make preset" },
    { "bc_import_use_config", "Use as config" },
    { "bc_import_refresh", "Refresh" },
    { "bc_import_running", "$1 $2%" },
    { "bc_import_console_note", "The console's 'bc_import' does the same, also in the main menu ('bc_import help')." },

    // the Baking tab
    { "bc_bake_header", "Bake what players built into the world" },
    { "bc_bake_intro", "Baked pieces become part of the world: every player's game draws them, so they cost no objects, no save size and no network traffic. Doors, chests, stations, beds, fires and lights stay real pieces, and nothing that gives items (food, flowers, crops) is ever baked. Each change starts as a dry run that says what it would do; Confirm does it." },
    { "bc_bake_layer_coming", "This world: its baked pieces are on their way from the server." },
    { "bc_bake_layer_none", "This world: no baked pieces yet." },
    { "bc_bake_layer", "This world: layer revision $1, $2 pieces in $3 zones." },
    { "bc_bake_running", "Running: $1. One change runs at a time; its last line says when it is done." },
    { "bc_bake_on_client", "You are a player on a server: changes go to the server, which makes them for its admins only." },
    { "bc_bake_around_header", "Around you" },
    { "bc_bake_radius", "Radius:" },
    { "bc_bake_metres", "$1 m" },
    { "bc_bake_town", "Town: doors, chests and stations become protected parts of the layer" },
    { "bc_bake_town_tip", "town: the pieces that stay real (doors, chests, stations, beds, fires, lights, signs) are kept as protected parts of the bake, so an undo or a later load of a town file finds them, and nobody can break or remove them. Pieces that are only comfort decor (rugs, chairs, banners) are baked and give no comfort; pieces that are only lights or fires you do not cook on become lit copies that never need fuel." },
    { "bc_bake_any", "Also pieces nobody built (ruins and the like)" },
    { "bc_bake_any_tip", "any: pieces without a builder (a location's walls, ruins) are baked too. A zone reset places a location again over them." },
    { "bc_bake_convert", "Convert: this world was made without Better Continents' maps" },
    { "bc_bake_convert_tip", "convert: a world of the game's own terrain becomes a Better Continents world that keeps that terrain and carries baked pieces. Every player then needs Better Continents. The dry run says when it is needed." },
    { "bc_bake_dry_bake", "Bake: dry run" },
    { "bc_bake_dry_unbake", "Unbake: dry run" },
    { "bc_bake_label_bake", "bake $1 m around $2, $3" },
    { "bc_bake_label_unbake", "unbake $1 m around $2, $3" },
    { "bc_bake_all", "All: a town file's pieces too" },
    { "bc_bake_all_tip", "all: unbaking also turns the pieces of a compiler's file (a town file) into real pieces, not only what was baked in game." },
    { "bc_bake_undo_header", "Undo and the way out" },
    { "bc_bake_dry_undo", "Undo the last change: dry run" },
    { "bc_bake_label_undo", "undo the last change" },
    { "bc_bake_dry_world", "Unbake the whole world: dry run" },
    { "bc_bake_label_world_all", "unbake the whole world, town files' pieces too" },
    { "bc_bake_label_world", "unbake the whole world" },
    { "bc_bake_world_note", "Unbaking the whole world makes every baked piece a real piece again: do it before removing Better Continents from a world (with All, a town file's pieces too)." },
    { "bc_bake_confirm_ok", "Confirm does what the dry run below says." },
    { "bc_bake_confirm_stale", "The options changed since the dry run, or a change is still running: run the dry run again." },
    { "bc_bake_confirm", "Confirm: $1" },
    { "bc_bake_town_header", "A town file (placements.bcp)" },
    { "bc_bake_dry_load", "Load the Directory's file: dry run" },
    { "bc_bake_label_load", "load placements.bcp from the Directory" },
    { "bc_bake_export", "Export this world's layer" },
    { "bc_bake_town_note", "Load brings the world's pieces in line with the file and keeps what players put in chests and stations; Export writes the layer as it is now, to share or to edit." },
    { "bc_bake_look_header", "Look" },
    { "bc_bake_info", "Info" },
    { "bc_bake_changes", "Changes" },
    { "bc_bake_check", "Check" },
    { "bc_bake_orphans", "Orphans" },
    { "bc_bake_dry_orphans", "Destroy orphans: dry run" },
    { "bc_bake_label_orphans", "destroy the orphans" },
    { "bc_bake_stats", "What is drawn here (stats)" },
    { "bc_bake_show", "Show baked pieces" },
    { "bc_bake_hide", "Hide baked pieces" },
    { "bc_bake_said_header", "What bc_bake said" },
    { "bc_bake_copy", "Copy" },
    { "bc_bake_clear", "Clear" },
    { "bc_bake_nothing", "Nothing yet. Info says what this world holds." },
    { "bc_bake_console_note", "The console's 'bc_bake' does the same ('bc_bake help'), with a box as well as a circle." },

    // the editor pack, in the Export tab and in the Import tab
    { "bc_editor_nan_amount", "the editor pack's Heightmap Amount is not a number (or 'auto')" },
    { "bc_editor_header", "Editor pack (Gaea and other terrain editors)" },
    { "bc_editor_pack", "Editor pack" },
    { "bc_editor_pack_what", "the ground as 32-bit floats, and masks" },
    { "bc_editor_pack_tip", "editor/: height.tif (32-bit float, the ground as Better Continents' value v), masks for water, slope, forest, biomes and locations, editor.json (how the pixels map to the world) and a README. Load it in Gaea (or World Machine, Houdini...), sculpt, save the height in editor/return/, and bring it back in the Import tab. Nothing else in the export changes." },
    { "bc_editor_float_files", "Float files:" },
    { "bc_editor_tiff", "TIFF (32-bit)" },
    { "bc_editor_r32", ".r32 (0 to 1)" },
    { "bc_editor_amount", "Editor amount (or auto)" },
    { "bc_editor_amount_note", "The Heightmap Amount of the pack's values: auto is the larger of 2 and this world's own (2 spans -30 to 370 m, the sea at 0.15)." },
    { "bc_editor_size", "Pack size: $1 px" },
    { "bc_editor_size_same", "same as the maps" },
    { "bc_editor_metres", "Also height-metres.tif (the same grid in metres)" },
    { "bc_editor_masks", "Masks" },
    { "bc_editor_mask_water", "Water" },
    { "bc_editor_mask_water_tip", "water.png: 255 where the ground is under the game's 30 m water plane." },
    { "bc_editor_mask_inland", "Inland water" },
    { "bc_editor_mask_inland_tip", "water-inland.png: water that is not the Ocean biome (lakes, rivers, marsh)." },
    { "bc_editor_mask_slope", "Slope" },
    { "bc_editor_mask_slope_tip", "slope.png: degrees / 90, 16-bit, from the float heights." },
    { "bc_editor_mask_forest", "Forest" },
    { "bc_editor_mask_forest_tip", "forest-density.png: how dense the forest is, 0 bare to 1 densest, 16-bit." },
    { "bc_editor_mask_biomes", "Biomes" },
    { "bc_editor_mask_biomes_tip", "biome-<name>.png: 255 where the biome is, one file for each biome that has ground." },
    { "bc_editor_mask_index", "Biome index" },
    { "bc_editor_mask_index_tip", "biome-index.png: the biome's number (biome-index.txt names them)." },
    { "bc_editor_mask_soft", "Soft biomes" },
    { "bc_editor_mask_soft_tip", "biome-soft-<name>.png: how much of the ground's height blend each biome has (16-bit); needs the zone-corner blend." },
    { "bc_editor_mask_protect", "Locations" },
    { "bc_editor_mask_protect_tip", "protect-locations.png: white around every town, dungeon and boss place, so a sculptor can keep them as they are." },
    { "bc_editor_estimate", "The pack: $1 float file(s) of $2 MB each and masks of 1 to 2 bytes a pixel before compression ($3 of 8 bits, $4 of 16, and a file for each biome); it takes about as long as the terrain pass of an export, and about the same memory." },
    { "bc_editor_big_note", "Past 8192 px the float file is over 256 MB; the heights go back as the 16-bit heightmap.png plus its fine file, up to 16384 px." },
    { "bc_editor_no_folder", "This export has no editor/ folder: export with the editor pack on first." },
    { "bc_editor_nothing_found", "nothing found" },
    { "bc_editor_return_header", "Editor return (the ground you made in Gaea or another editor)" },
    { "bc_editor_return_intro", "Save the editor's height in the export's editor/return/ folder (height.tif, or .r32), then press Bring it back: a new folder <export>-edited is made beside the export with heightmap.png and its fine file, and the other maps copied. Pick that folder above and Make preset." },
    { "bc_editor_found", "Found: editor/return/$1" },
    { "bc_editor_orientation", "Orientation:" },
    { "bc_editor_orient_auto", "auto" },
    { "bc_editor_values", "Values are:" },
    { "bc_editor_unit_pack", "the pack's (Raw build)" },
    { "bc_editor_unit_metres", "metres" },
    { "bc_editor_amount_auto", "Pick the Heightmap Amount to hold the edited heights (amount=auto)" },
    { "bc_editor_sea_auto", "Pick the Sea Level so the deepest ground fits (sealevel=auto)" },
    { "bc_editor_preset_after", "Make the New World preset from the result at once" },
    { "bc_editor_bring_back", "Bring it back" },
    { "bc_editor_last", "Last: $1" },
    { "bc_editor_last_made", "Last: made $1" },
    { "bc_editor_console_note", "The console's 'bc_import edited' does the same ('bc_import edited help')." },

    // the Debug Mode settings window (Alt+F8): its own chrome only
    { "bc_debug_mode_on", "Better Continents Debug Mode Enabled!" },
    { "bc_debug_button", "Better Continents" },
    { "bc_debug_settings_title", "Better Continents World Settings" },
    { "bc_debug_footer", "Alt+F8 closes · drag by any empty part to move" },
    { "bc_debug_close_tip", "Closes this window. What you changed stays." },
    { "bc_debug_on", "Enabled" },
    { "bc_debug_off", "Disabled" },

    // the loading plate: what shows while Better Continents works before the world is there
    { "bc_plate_download_layer", "Better Continents: downloading the baked pieces of this world from the server ..." },
    { "bc_plate_init_layer_cache", "Better Continents: initializing from the cached baked pieces" },
    { "bc_plate_download_settings", "Better Continents: downloading world settings from server ..." },
    { "bc_plate_init_cache", "Better Continents: initializing from cached config" },
    { "bc_plate_init_server", "Better Continents: initializing from server config" },
    { "bc_plate_alt_rebuild", "Better Continents: rebuilding alt-biome sectors ..." },
    { "bc_plate_zones_prepare", "Better Continents: preparing to regenerate the zones ..." },
    { "bc_plate_zones_regen", "Better Continents: regenerating the zones, $1% ..." },
    { "bc_plate_zones_count", "Better Continents: counting the zones to regenerate ..." },

    // the New World screen
    { "bc_newworld_preparing", "Better Continents is preparing the world's maps." },
    { "bc_newworld_label", "Better Continents Preset" },
    { "bc_newworld_disabled", "Disabled" },
    { "bc_newworld_from_config", "From Config" },

    // bc_msg_: English the code keeps (compared, logged or sent) and BcText.Shown translates when it is shown
    { "bc_msg_tarn_lakes_off", "Better Continents' lakes are off while the Tarn mod is installed. Remove Tarn to use Better Continents' own." },
    { "bc_msg_conn_settings_corrupt", "Better Continents: settings from server were corrupted during transfer, please reconnect!" },
    { "bc_msg_conn_cache_failed", "Better Continents: cached world settings failed to load ($1), please reconnect to download them again!" },
    { "bc_msg_conn_cache_corrupt", "Better Continents: cached world settings are corrupted, please reconnect to download them again!" },
    { "bc_msg_conn_version_enabled", "Better Continents: world has the mod enabled, but server $1 and client $2 versions don't match" },
    { "bc_msg_conn_version_enabled2", "Better Continents: world has Better Continents enabled, but server $1 and client $2 mod versions don't match" },
    { "bc_msg_conn_version_local", "Better Continents: local mod version doesn't match the servers (local one is $1, server one is unknown)" },
    { "bc_msg_conn_layer_unknown", "Better Continents: the server sent the baked pieces of this world in a form this version does not know, please reconnect!" },
    { "bc_msg_conn_layer_corrupt", "Better Continents: the baked pieces of this world were corrupted during transfer, please reconnect!" },
    { "bc_msg_conn_layer_patch", "Better Continents: the patch does not fit this machine's layer" },
    { "bc_msg_conn_layer_failed", "Better Continents: the baked pieces of this world failed to load ($1), please reconnect to download them again!" },
    { "bc_msg_conn_layer_cache_failed", "Better Continents: the cached baked pieces failed to load ($1), please reconnect to download them again!" },
    { "bc_msg_conn_layer_cache_corrupt", "Better Continents: the cached baked pieces are corrupted, please reconnect to download them again!" },
    { "bc_msg_reason_running", "an export is already running" },
    { "bc_msg_reason_not_allowed", "world export is not allowed here" },
    { "bc_msg_reason_no_world", "no world is loaded" },
    { "bc_msg_reason_not_init", "Better Continents is not initialised" },
    { "bc_msg_blocked_server", "the server does not allow world export (its Allow Export is off)" },
    { "bc_msg_blocked_config", "Allow Export is off in this game's Better Continents config" },
    { "bc_msg_invalid_amount", "the heightmap amount must be above 0 and at most $1, the config's range (got $2)" },
    { "bc_msg_invalid_sea", "the sea level must be 0 to 1 (got $1)" },
    { "bc_msg_invalid_heat", "the heat scale must be above 0 and at most 100 (got $1)" },
    { "bc_msg_invalid_no_maps", "every map is switched off" },
    { "bc_msg_invalid_editor_amount", "the editor amount must be 0 (automatic) or 0.01 to $1 (got $2)" },
    { "bc_msg_load_done", "Load $1 done." },
    { "bc_msg_unbake_done", "Unbake $1 done: $2 pieces." },
    { "bc_msg_undo_done", "Undo of $1 $2 done." },
    { "bc_msg_drop_done", "Drop $1 done: $2 records." },
    { "bc_msg_bake_done", "Bake $1 done: $2 pieces baked." },
    { "bc_msg_kind_bake", "bake" },
    { "bc_msg_kind_unbake", "unbake" },
    { "bc_msg_kind_drop", "drop" },
    { "bc_msg_kind_load", "load" },
    { "bc_msg_kind_operation", "operation" },
    { "bc_msg_phase_idle", "Idle" },
    { "bc_msg_phase_starting", "Starting" },
    { "bc_msg_phase_cancelling", "Cancelling" },
    { "bc_msg_phase_done", "Done" },
    { "bc_msg_phase_cancelled", "Cancelled" },
    { "bc_msg_phase_failed", "Failed" },
    { "bc_msg_phase_zone_corners", "Sampling zone corners" },
    { "bc_msg_phase_heights", "Sampling heights" },
    { "bc_msg_phase_terrain_masks", "Sampling terrain masks" },
    { "bc_msg_phase_fine_png", "Writing heightmap-fine.png" },
    { "bc_msg_phase_biomes", "Sampling biomes" },
    { "bc_msg_phase_forest", "Sampling forest" },
    { "bc_msg_phase_heat", "Sampling heat" },
    { "bc_msg_phase_alt_biomes", "Sampling alt biomes" },
    { "bc_msg_phase_locations", "Placing locations" },
    { "bc_msg_phase_locationmap", "Writing locationmap.png" },
    { "bc_msg_phase_sources", "Copying sources" },
    { "bc_msg_phase_layer", "Writing the baked layer" },
    { "bc_msg_phase_lakes", "Writing the lakes and the clearing mask" },
    { "bc_msg_phase_text_files", "Writing export.cfg, README.txt and manifest.json" },
    { "bc_msg_phase_preset", "Making the New World preset" },
    { "bc_msg_phase_editor_corners", "Sampling editor zone corners" },
    { "bc_msg_phase_editor_biomes", "Looking for the biomes" },
    { "bc_msg_phase_editor_pack", "Sampling the editor pack" },
    { "bc_msg_phase_editor_description", "Writing the editor pack's description" },
    { "bc_msg_phase_return_reading", "Reading the export" },
    { "bc_msg_phase_return_heights", "Looking at the heights" },
    { "bc_msg_phase_return_copy", "Copying the other maps" },
    { "bc_msg_phase_return_heightmap", "Writing heightmap.png" },
    { "bc_msg_phase_import_preset", "Making the preset \"$1\"" },
  };

  private static Dictionary<string, string> current = English;

  /// <summary>The language Better Continents' words are in now (the last Localization.SetupLanguage).</summary>
  internal static string Language { get; private set; } = "English";

  internal static void SetCurrent(string? language, Dictionary<string, string>? words)
  {
    Language = language ?? "English";
    current = words ?? English;
    lock (ShownLock)
      shownCache.Clear();
  }

  /// <summary>A word in the player's language. A key that is nowhere comes back as itself (the checker finds it before a player does).</summary>
  internal static string L(string key)
  {
    if (current.TryGetValue(key, out var text) || English.TryGetValue(key, out text))
      return text;
    return key;
  }

  /// <summary>A word with $1 $2 ... replaced by <paramref name="words"/>. Never throws.</summary>
  internal static string L(string key, params object?[] words) => Insert(L(key), words);

  /// <summary>The English line, for the log and for text that travels to other machines.</summary>
  internal static string En(string key, params object?[] words) => Insert(English.TryGetValue(key, out var text) ? text : key, words);

  /// <summary>"_one" for exactly 1, else "_many" (each language words both as it can). $1 is the count, the other words follow.</summary>
  internal static string Count(string stem, int n, params object?[] words)
  {
    var all = new object?[(words?.Length ?? 0) + 1];
    all[0] = n;
    if (words != null)
      Array.Copy(words, 0, all, 1, words.Length);
    return L(stem + (n == 1 ? "_one" : "_many"), all);
  }

  // One pass, so a value that holds "$1" is never read as a placeholder. $1 to $9.
  private static string Insert(string text, object?[]? words)
  {
    if (words == null || words.Length == 0 || text.IndexOf('$') < 0)
      return text;
    var sb = new StringBuilder(text.Length + 24);
    for (int i = 0; i < text.Length; i++)
    {
      char c = text[i];
      if (c == '$' && i + 1 < text.Length && text[i + 1] >= '1' && text[i + 1] <= '9')
      {
        int n = text[i + 1] - '1';
        if (n < words.Length)
        {
          sb.Append(Word(words[n]));
          i++;
          continue;
        }
      }
      sb.Append(c);
    }
    return sb.ToString();
  }

  private static string Word(object? w)
  {
    if (w == null)
      return "";
    if (w is string s)
      return s;
    if (w is IFormattable f)
      return f.ToString(null, CultureInfo.InvariantCulture);
    return w.ToString() ?? "";
  }

  // ---- text that comes as English ---------------------------------------------------------------------------------------------

  private static readonly object ShownLock = new();
  private static readonly Dictionary<string, string> shownCache = [];
  private static Dictionary<string, string>? exactIndex;
  private static List<(string Key, Regex Match, int Holes)>? templates;

  /// <summary>An English sentence the code kept as English (a phase, a reason, a message from the server) in the player's language: the bc_msg_ key whose English it is,
  /// exactly or as a template (the kind words in its holes too). English that no key knows comes back as it was.</summary>
  internal static string Shown(string? english)
  {
    if (string.IsNullOrEmpty(english))
      return english ?? "";
    lock (ShownLock)
    {
      if (shownCache.TryGetValue(english!, out var hit))
        return hit;
      string result;
      try
      {
        result = Resolve(english!);
      }
      catch (Exception)
      {
        result = english!;
      }
      if (shownCache.Count > 400)
        shownCache.Clear();
      shownCache[english!] = result;
      return result;
    }
  }

  private static string Resolve(string text)
  {
    BuildShownIndex();
    if (exactIndex!.TryGetValue(text, out var key))
      return L(key);
    foreach (var (templateKey, match, holes) in templates!)
    {
      var m = match.Match(text);
      if (!m.Success)
        continue;
      var words = new object?[holes];
      for (int i = 1; i <= holes; i++)
      {
        // A word in a hole is translated only when it is one of the kind words ("bake", "unbake"...): a world's or a preset's name that happens to read like a phrase is left alone.
        var w = m.Groups["w" + i].Value;
        words[i - 1] = exactIndex!.TryGetValue(w, out var wordKey) && wordKey.StartsWith("bc_msg_kind_", StringComparison.Ordinal) ? L(wordKey) : w;
      }
      return L(templateKey, words);
    }
    return text;
  }

  private static void BuildShownIndex()
  {
    if (exactIndex != null)
      return;
    var exact = new Dictionary<string, string>();
    var list = new List<(string, Regex, int)>();
    foreach (var kv in English)
    {
      if (!kv.Key.StartsWith("bc_msg_", StringComparison.Ordinal))
        continue;
      int holes = 0;
      for (int i = 1; i <= 9; i++)
        if (kv.Value.Contains("$" + i))
          holes = i;
      if (holes == 0)
      {
        if (!exact.ContainsKey(kv.Value))
          exact[kv.Value] = kv.Key;
        continue;
      }
      string pattern = "^" + Regex.Escape(kv.Value) + "$";
      for (int i = 1; i <= 9; i++)
        pattern = pattern.Replace(Regex.Escape("$" + i), "(?<w" + i + ">.+?)");
      list.Add((kv.Key, new Regex(pattern, RegexOptions.CultureInvariant | RegexOptions.Singleline), holes));
    }
    templates = list;
    exactIndex = exact;
  }
}

internal static class BcLocalization
{
  internal const string ResourcePrefix = "BetterContinents.Translations.";
  internal const string TemplateFile = "TEMPLATE-English.json";
  internal static string OverrideDir => Path.Combine(Paths.ConfigPath, "BetterContinents", "Translations");

  /// <summary>Every language Better Continents knows and its words: English, the built-in nine, and the player's overrides.</summary>
  internal static readonly Dictionary<string, Dictionary<string, string>> Languages = [];

  /// <summary>Languages and token counts loaded, for the log and the test driver.</summary>
  internal static readonly Dictionary<string, int> Loaded = [];

  private static readonly AccessTools.FieldRef<Localization, Dictionary<string, string>> Translations =
    AccessTools.FieldRefAccess<Localization, Dictionary<string, string>>("m_translations");

  private static bool setUp;

  /// <summary>BetterContinents.Awake: reads the built-in and the override files once, and gives words to a Localization that is already up (a later one gets them from
  /// the SetupLanguage postfix). Harmless on a dedicated server: no Localization is built here, and nothing here draws.</summary>
  internal static void Init()
  {
    Setup();
    var loc = AccessTools.Field(typeof(Localization), "m_instance")?.GetValue(null) as Localization;
    if (loc != null)
      Apply(loc, loc.GetSelectedLanguage());
  }

  private static void Setup()
  {
    if (setUp)
      return;
    setUp = true;

    Languages.Clear();
    Languages["English"] = new Dictionary<string, string>(BcText.English);

    try
    {
      LoadEmbedded();
    }
    catch (Exception e)
    {
      BetterContinents.LogWarning($"Localization: the built-in translations were not loaded (English stays): {e.Message}");
    }

    try
    {
      LoadOverrides();
    }
    catch (Exception e)
    {
      BetterContinents.LogWarning($"Localization: the translation overrides were not loaded: {e.Message}");
    }

    Loaded.Clear();
    var parts = new List<string>();
    foreach (var kv in Languages)
    {
      Loaded[kv.Key] = kv.Value.Count;
      parts.Add($"{kv.Key} {kv.Value.Count}");
    }
    BetterContinents.Log($"Localization: {Loaded.Count} languages, {BcText.English.Count} tokens ({string.Join(", ", parts)}).");

    WriteTemplate();
  }

  /// <summary>The words for <paramref name="language"/>: English, then the language on top.</summary>
  internal static Dictionary<string, string> WordsFor(string? language)
  {
    var words = new Dictionary<string, string>(BcText.English);
    if (!string.IsNullOrEmpty(language) && language != "English" && Languages.TryGetValue(language!, out var lang))
      foreach (var kv in lang)
        words[kv.Key] = kv.Value;
    else if (Languages.TryGetValue("English", out var en))
      foreach (var kv in en)
        words[kv.Key] = kv.Value;   // an English override file
    return words;
  }

  /// <summary>From the Localization.SetupLanguage postfix, and from Init: puts Better Continents' words for <paramref name="language"/> into the game's dictionary,
  /// empties its cache, and tells the New World panel.</summary>
  internal static void Apply(Localization? loc, string? language)
  {
    if (!setUp)
      Setup();

    if (string.IsNullOrEmpty(language))
      language = BcText.Language;

    var words = WordsFor(language);
    BcText.SetCurrent(language, words);

    if (loc == null)
      return;

    try
    {
      var map = Translations(loc);
      foreach (var kv in words)
        map[kv.Key] = kv.Value;

      // Localize keeps an LRU cache of what it has already translated: without a flush a word it met in the old language stays in it.
      var cache = AccessTools.Field(typeof(Localization), "m_cache")?.GetValue(loc);
      cache?.GetType().GetMethod("EvictAll")?.Invoke(cache, null);
    }
    catch (Exception e)
    {
      BetterContinents.LogWarning($"Localization: Better Continents' words could not be added to the game's: {e.Message}");
    }

    try
    {
      // The New World panel's own texts (the preset label and the dropdown's "Disabled" and "From Config") follow a change of language.
      Presets.OnLanguageChanged();
    }
    catch (Exception e)
    {
      BetterContinents.LogWarning($"Localization: the New World panel was not relabelled: {e.Message}");
    }
  }

  private static void LoadEmbedded()
  {
    var asm = typeof(BcLocalization).Assembly;
    foreach (var name in asm.GetManifestResourceNames())
    {
      if (!name.StartsWith(ResourcePrefix, StringComparison.Ordinal) || !name.EndsWith(".json", StringComparison.Ordinal))
        continue;
      var lang = name.Substring(ResourcePrefix.Length, name.Length - ResourcePrefix.Length - ".json".Length);
      try
      {
        using var s = asm.GetManifestResourceStream(name);
        if (s == null)
          continue;
        using var r = new StreamReader(s, Encoding.UTF8);
        Merge(lang, r.ReadToEnd(), "built-in " + lang);
      }
      catch (Exception e)
      {
        BetterContinents.LogWarning($"Localization: the built-in {lang} translation was skipped: {e.Message}");
      }
    }
  }

  private static void LoadOverrides()
  {
    var root = OverrideDir;
    if (!Directory.Exists(root))
      return;

    foreach (var dir in Directory.GetDirectories(root))
    {
      var lang = Path.GetFileName(dir);
      foreach (var file in Directory.GetFiles(dir, "*.json"))
      {
        try
        {
          Merge(lang, File.ReadAllText(file, Encoding.UTF8), file);
          BetterContinents.Log($"Translation override loaded: {lang}/{Path.GetFileName(file)}");
        }
        catch (Exception e)
        {
          BetterContinents.LogWarning($"Translation override {file} skipped: {e.Message}");
        }
      }
    }
  }

  private static void Merge(string lang, string json, string source)
  {
    if (string.IsNullOrEmpty(lang) || !char.IsUpper(lang[0]))
    {
      BetterContinents.LogWarning($"{source}: '{lang}' is not a Valheim language name (for example German, Portuguese_Brazilian); skipped.");
      return;
    }

    var parsed = BcFlatJson.Parse(json);
    if (!Languages.TryGetValue(lang, out var words))
      Languages[lang] = words = [];

    int unknown = 0;
    foreach (var kv in parsed)
    {
      var key = kv.Key.TrimStart('$');
      if (string.IsNullOrEmpty(kv.Value))
        continue;   // empty = "not translated yet": English shows
      if (!BcText.English.ContainsKey(key))
      {
        unknown++;
        continue;
      }
      words[key] = kv.Value;
    }
    if (unknown > 0)
      BetterContinents.LogWarning($"{source}: {unknown} unknown key(s) ignored.");
  }

  // The current English source next to the overrides, for anyone writing a translation. It sits at the folder's top level, where nothing is loaded from, and is
  // rewritten only when the English changed.
  private static void WriteTemplate()
  {
    try
    {
      var text = BcFlatJson.Write(BcText.English);
      var path = Path.Combine(OverrideDir, TemplateFile);
      if (File.Exists(path) && File.ReadAllText(path, Encoding.UTF8) == text)
        return;
      Directory.CreateDirectory(OverrideDir);
      File.WriteAllText(path, text, new UTF8Encoding(false));
    }
    catch (Exception e)
    {
      BetterContinents.LogWarning($"Localization: the translation template was not written (non-fatal): {e.Message}");
    }
  }
}

/// <summary>The game's language was set up (at load, and on every change in the settings): Better Continents' words go in after the game's own.</summary>
[HarmonyPatch(typeof(Localization), nameof(Localization.SetupLanguage))]
internal static class BcLocalizationSetupLanguage
{
  [HarmonyPostfix]
  private static void Postfix(Localization __instance, string language)
  {
    try
    {
      BcLocalization.Apply(__instance, language);
    }
    catch (Exception e)
    {
      BetterContinents.LogWarning($"Localization: {e.Message}");
    }
  }
}

/// <summary>A message that comes from a server (the "Bake 3 done" lines, over the game's ShowMessage RPC) is English on the wire and is shown in the player's language.</summary>
[HarmonyPatch(typeof(MessageHud), "RPC_ShowMessage")]
internal static class BcMessageFromServer
{
  [HarmonyPrefix]
  private static void Prefix(ref string text)
  {
    try
    {
      text = BcText.Shown(text);
    }
    catch (Exception)
    {
      // shown as sent
    }
  }
}

/// <summary>A JSON object of string values, nothing more: what a translation file is. Anything else (a nested object, a number, a trailing comma) is an error, and the
/// file is skipped with a warning.</summary>
internal static class BcFlatJson
{
  public static Dictionary<string, string> Parse(string? json)
  {
    var result = new Dictionary<string, string>();
    int i = 0;
    if (json == null)
      throw new FormatException("empty file");
    if (json.Length > 0 && json[0] == '﻿')
      i++;   // a BOM is tolerated here; check_translations refuses it in the repo

    Skip(json, ref i);
    Expect(json, ref i, '{');
    Skip(json, ref i);
    if (Peek(json, i) == '}')
    {
      i++;
      return End(json, i, result);
    }

    while (true)
    {
      Skip(json, ref i);
      var key = ReadString(json, ref i);
      Skip(json, ref i);
      Expect(json, ref i, ':');
      Skip(json, ref i);
      var value = ReadString(json, ref i);
      result[key] = value;
      Skip(json, ref i);
      char c = Peek(json, i);
      if (c == ',')
      {
        i++;
        continue;
      }
      if (c == '}')
      {
        i++;
        return End(json, i, result);
      }
      throw new FormatException($"',' or '}}' expected at character {i}");
    }
  }

  private static Dictionary<string, string> End(string json, int i, Dictionary<string, string> result)
  {
    Skip(json, ref i);
    if (i < json.Length)
      throw new FormatException($"text after the closing '}}' at character {i}");
    return result;
  }

  private static char Peek(string s, int i) => i < s.Length ? s[i] : '\0';

  private static void Skip(string s, ref int i)
  {
    while (i < s.Length && char.IsWhiteSpace(s[i]))
      i++;
  }

  private static void Expect(string s, ref int i, char c)
  {
    if (Peek(s, i) != c)
      throw new FormatException($"'{c}' expected at character {i}");
    i++;
  }

  private static string ReadString(string s, ref int i)
  {
    Expect(s, ref i, '"');
    var sb = new StringBuilder();
    while (true)
    {
      if (i >= s.Length)
        throw new FormatException("a string never ends");
      char c = s[i++];
      if (c == '"')
        return sb.ToString();
      if (c != '\\')
      {
        sb.Append(c);
        continue;
      }
      if (i >= s.Length)
        throw new FormatException("a string never ends");
      char e = s[i++];
      switch (e)
      {
        case '"': sb.Append('"'); break;
        case '\\': sb.Append('\\'); break;
        case '/': sb.Append('/'); break;
        case 'b': sb.Append('\b'); break;
        case 'f': sb.Append('\f'); break;
        case 'n': sb.Append('\n'); break;
        case 'r': sb.Append('\r'); break;
        case 't': sb.Append('\t'); break;
        case 'u':
          if (i + 4 > s.Length)
            throw new FormatException("a \\u escape is cut short");
          sb.Append((char)int.Parse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
          i += 4;
          break;
        default:
          throw new FormatException($"unknown escape \\{e} at character {i - 1}");
      }
    }
  }

  public static string Write(Dictionary<string, string> words)
  {
    var sb = new StringBuilder("{\n");
    int n = 0;
    foreach (var kv in words)
    {
      sb.Append("  ").Append(Quote(kv.Key)).Append(": ").Append(Quote(kv.Value));
      sb.Append(++n < words.Count ? ",\n" : "\n");
    }
    return sb.Append("}\n").ToString();
  }

  private static string Quote(string s)
  {
    var sb = new StringBuilder("\"");
    foreach (char c in s)
    {
      switch (c)
      {
        case '"': sb.Append("\\\""); break;
        case '\\': sb.Append("\\\\"); break;
        case '\n': sb.Append("\\n"); break;
        case '\r': sb.Append("\\r"); break;
        case '\t': sb.Append("\\t"); break;
        default: sb.Append(c); break;
      }
    }
    return sb.Append('"').ToString();
  }
}
