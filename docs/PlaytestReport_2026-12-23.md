# Playtest report, 2026-12-23

The v3 web build (`revamp/v2` at 34be4ff) was played in a real browser (Ego Lite) without `?demo=1`. Bugs were fixed on `revamp/v3-playtest-fixes`.

**How it was played.** An agent sent real key presses, clicks and mouse drags, and read the result from the screen. It was not blind play: the agent knew from the project files where the hazards stand, and used the on-screen map to steer. A person who has never seen the site may still get stuck in places this check did not reach.

## What was played

| Part | Played |
|---|---|
| Tutorial | Start to finish, again after the fixes |
| EP1 to EP5 | Each from briefing to debrief at least once. EP1, EP2 and EP3 were replayed several times on fixed builds |
| Hazard Hunt, Practice Round | One full round each, to the result page |
| Settings | Volume and mute (checked on the audio signal), text size 150% |
| Skip the gate | Yes |
| Wrong answers | Wrong quiz answer, rule, energy, kit, spot, weather call, ladder setup, end check; empty text answers; a false alarm on a look-alike |
| Early shift end, time running out | Yes, both to the debrief |
| Window sizes | Menu at 2560x1080, 1024x768, 844x390 and 500x900. In a shift at 1024x768, 844x390 and 1280x540, including resizing during play |

One run was not one build: fixes were made between runs, so the episodes were not all replayed on the last build.

## Bugs

Status: **seen** = the fix was seen working in the browser. **test** = covered by an automated test, not seen in the browser. **fixed** = changed, neither seen nor tested on its own.
Screenshot names refer to `Captures/play/` on the build PC (not in git). Sheets in git: `docs/media/playtest_world_1.jpg`, `playtest_world_2.jpg`, `playtest_ui.jpg`, `playtest_play.jpg`.

### Critical

| Bug | Status | Before | After |
|---|---|---|---|
| EP2: an invisible sphere around the spoil pile blocks the player | seen | `b15_spoil_sphere` | |
| EP4, Hazard Hunt: the crane's invisible box walls off the site | seen | `b19_crane_wall` | `b19_after_at_crane` |
| EP5: uncapped rebar sits inside a solid stair tower and cannot be reported | seen | `b39_rebar_inside_tower` | `b39_after_rebar` |

### High

| Bug | Status | Before | After |
|---|---|---|---|
| An incident while the kit is being fetched blocks every later fix | test | | |
| Choosing a fix cancels a stop that was already called | seen | | `b50_stop_held_while_fetching` |
| EP1: extension cords are invisible walls | seen | `b06_cord_wall` | `b06_after_walked_across` |
| EP1: the gap between the trailers cannot be entered | seen | | `b22_after_gap` |
| EP1: water, rest and shade (the best control) never counts as fixed | seen, test | | `b52_after_water` |
| EP2: no way out after falling into the trench | seen | `b26_trench_end_hole` | `b26_after_trench` |
| EP2: a photo is refused with the trench worker in the brackets | seen, test | `b59_worker_framed_refused` | `b59_after_accepted` |
| EP2: the dust monitor says "move closer" at 2 m | seen, test | `b57_dust_move_closer` | `b57_after_dust` |
| EP3: no way onto the deck, open edges, stair towers are solid blocks | seen | `b27_before` | `b27_after_stairtower`, `b27_after_deck` |
| EP3: the player falls through the correct hole cover | seen, test | | `b29_after_hole` |
| EP4: roof rails in the wrong place, real openings and an edge open | seen | `b32_roof_openings` | `b32_after_roof` |
| EP5: the photo target of the safe boom is empty sky | test | `b40_boom_safe_twin_empty_sky` | |
| Tablet: the full view is small and hard to read | seen | `b13_debrief_small_red` | `b13_after_fullview`, `b13_after_debrief` |
| Tablet: the page keeps its old size after a window resize and can leave the screen | seen | `b66_resize_page_off_screen_before`, `b66_resize_small_page_before` | `b66_after_wide`, `b66_after_small` |
| Photo help does not say to step back when the subject does not fit | seen | `b11_step_back_when_too_far` | `b11b_step_back_framed` |
| Tutorial card covers Submit | seen | `b45_tutorial_card_covers_submit` | `b45_after_card_clear` |

### Medium

| Bug | Status | Before | After |
|---|---|---|---|
| Finishing a hands-on task with E also takes a photo, costs time and hides the result | seen, test | `b65_photo_after_set` | `b65_after_one_press` |
| EP1: roof ladder sunk into the trailer wall | seen | `b53_ladder_in_wall` | `b53_after_ladder` |
| EP3: deck ladder runs through a column and ends under the deck | seen, test | `b64_deck_ladder_before` | `b64_after_deck_ladder`, `b64_after_deck_ladder_fixed` |
| EP1: the GFCI box floats | seen | `b48_gfci_floating_box` | `b48_after_gfci` |
| EP1, EP2: fixed hazards do not show the control (ladder, water station, wet saw, spoil) | seen | `b52_saw_before`, `b52_spoil_before` | `b52_after_ladder`, `b52_after_water`, `b52_after_saw`, `b52_spoil_after` |
| EP2: barricade cones are plain cylinders | test | `b62_cones_are_cylinders` | |
| EP2: cones of the finished barricade hang over the trench | seen, test | | `b62_after_ring` |
| The best weather answer is always the first one | seen | | `b58_after_weather_order` |
| Ladder setup panel covers the map | seen | `b54_ladder_panel_over_map` | `b54_after_ladder_panel` |
| Tablet: energy buttons cut off after changing the view | seen | `b46_grid_cut_after_toggle` | `b46_after_grid` |
| Text size 150%: notes cover answers, HUD boxes and menu labels overlap | seen | `b38_note_covers_page_150`, `b38_hud_overlap_150`, `b37_menu_150_text` | `b38_after_full_150`, `b38_after_hud_150`, `b37_after_menu` |
| Empty text answers get no reply | seen | `b34_empty_review_silent` | `b34_after_hint`, `b34_after_review_hint` |
| A photo is refused although everything is visible | seen | `b36_photo_refused_all_visible` | `b59_after_accepted` |
| A bad photo ticks the checklist | test | `b05_checklist_on_bad_photo` | |
| Tutorial photo help disagrees with the camera | seen | `b04_allinframe_hidden` | |
| EP1: opening shot badly framed | seen | `b02_cut_ray_back`, `b02_cut_dumpster` | `b02_after_intro` |
| EP3: HOLE is mirrored | seen | `b29_hole_mirrored` | `b29_after_hole` |
| EP3: the tied-off worker has no lanyard | seen | | `b30_after_tieoff` |
| EP4: the sling is drawn as blocks | seen | `b31_sling_blocks` | `b31_after_sling` |
| EP4: the outrigger is a lone post | seen | | `b33_after_outrigger` |
| EP5: the backing mixer stands nose first | seen | `b41_backing_mixer_nose_first` | `b41_after_mixer` |
| EP5: the power line sign is blank | seen | `b42_line_sign_blank` | `b42_after_sign` |
| Hands-on: photo prompt and radio note overlap the task, hold bar starts full | seen | `b07_handson_photo_prompt`, `b08_radio_under_panel`, `b12_hold_bar_full` | `b12_after_hold_bar` |
| Completion code page stays on "sending" | seen | `b14_code_sending` | |
| Menu text cut off at 1024x768 | seen | `b20_1024_menu`, `b56_1024_150_title` | `b20_after_1024`, `b56_after_1024_150` |
| Hints and camera brackets drawn over the map | seen | `b21_map_brackets_hint` | |
| Stop-work banner covers the card | seen | `b25_stopwork_over_card` | `b25_after_card` |
| A crew reminder counts as "fixed" | seen | | |

### Low

| Bug | Status | Before | After |
|---|---|---|---|
| Pale line in the sky | seen | `b44_sky_seam_before` | `b44_after_sky` |
| EP4: skylights are blank boxes | seen | `b35_skylight_plain_box` | `b35_after_skylight` |
| Checklist message covers the page title | seen | `b28_toast_over_title` | |
| Review box shows one line | seen | `b10_review_one_line` | |
| Hazard Hunt result has an empty heading | seen | `hunt_result` | `practice_result` |
| Hazard Hunt says "5.1 min of 10" in a 3 minute round | fixed | | |
| Deck ladder setup says 12 ft up; the deck is 14 ft | seen | | `b54_after_ladder_panel` |
| Ray's reply ignores a stated consequence such as "bury" | test | | |
| An incident with an injury is headed "What almost happened" | fixed | | |
| Sweat drops cut off, "Good call" said twice | fixed | | |
| Tutorial: the player can walk away behind an open card | seen | | |

### Open

| Issue | Severity | Note |
|---|---|---|
| Swing radius rule carries the internal note "SME check" | decision | Hidden from players now. The citation itself needs the owner or a safety expert. `b24_sme_check_note` |
| HUD text is very small at 844x390 | low | Text size 150% helps |
| Settings and pause panel do not grow with text size | low | |
| Excavator tracks look smeared close up | low | Generated mesh |
| Map label "Toilets/wash/shade" cut at the left edge | low | |
| Console warning: FSR upscaling shader not supported, that pass is skipped | low | No visible fault seen |
| Ray says "The worker in unshored 6 ft trench?" | low | Grammar |

No missing or magenta textures were seen. The browser console showed two warnings and no errors: the local non-HTTPS address, and a URP upscaling shader (FSR) that this WebGL build does not support.

## Tests on the final code (b8270d6)

| Suite | Result |
|---|---|
| Unity EditMode | 206 of 206 passed |
| Unity PlayMode | 67 passed, 0 failed, 12 skipped (video and picture capture tests) |
| Core rules (`dotnet`) | 113 passed |
| Web API (`api_events_withdraw`, `api_scores`) | passed |
| `?demo=1` run in the browser | finished, about 43 frames per second |

Built and tested with Unity 6000.4.9f1; the project is pinned to 6000.3.25f1, which is not installed on this PC.

## Not covered

A person playing, a real phone or touch screen, a real gamepad, a VR headset, browsers other than Ego Lite (Chromium), the live site and its database.
