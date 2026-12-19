# Accessibility QA checklist (F05)

No checklist existed in Documentation; this one is written from the F05 task, feature F-136 and the settings in the game.
Status words: AUTO = a test checks it (the test has to be run; writing it is not a pass), MANUAL = a person has to check it,
NOT MET = the game does not do it yet.

| ID | Item | Status | Check |
|----|------|--------|-------|
| A01 | Title, garage, route select, settings and lobby work with a pad alone | AUTO | MenuAccessPlayModeTests.Garage_And_Route_Select_Work_By_Pad_Alone, UiFlowPlayModeTests |
| A02 | A network address can be typed without a keyboard | AUTO | MenuAccessPlayModeTests.Join_Address_Can_Be_Typed_By_Pad_Alone |
| A03 | The player's name can be typed without a keyboard (Latin letters and digits) | AUTO | AccessibilityPlayModeTests.The_Name_Can_Be_Typed_By_Pad_Alone; other scripts still need a keyboard |
| A04 | Station, seat, bag, PA, genre, rest, help, view, ladder and gear actions can be rebound | AUTO | AccessibilityPlayModeTests.Every_Action_Can_Be_Rebound_On_The_Controls_Page, MenuAccessPlayModeTests.Keys_Can_Be_Rebound_And_The_Game_Follows, KeyBindingsTests |
| A05 | Walking, steering, throttle, brake, station numbers, restart and menu keys can be rebound, and no key map locks the player out | AUTO | AccessibilityPlayModeTests.Walking_Driving_And_Station_Numbers_Follow_The_New_Keys and .No_Key_Map_Locks_The_Player_Out_Of_The_Menu, KeyRemapTests (menu keys cannot be emptied, Reset to defaults). Esc, Enter, the arrows and pad A / B / Start / Back are fixed on purpose |
| A06 | A pad button can be assigned to an action on the Controls page | AUTO (injected button) / MANUAL (real pad) | AccessibilityPlayModeTests.Every_Action_Can_Be_Rebound_On_The_Controls_Page; a real pad needs a person |
| A07 | On-screen key help follows the rebound keys | AUTO | AccessibilityPlayModeTests.Key_Help_Names_The_Bound_Keys, KeyRemapTests.Every_Key_Token_In_Every_Table_Is_Known. Esc, Enter, arrows and pad names are written out |
| A08 | Game sounds have captions that can be switched on | AUTO | MenuAccessPlayModeTests.Captions_Show_Sounds_Only_When_Switched_On, SubtitleCaptionsTests |
| A09 | Spoken lines have subtitles | NOT APPLICABLE YET | the game has no voice lines |
| A10 | The interface can be enlarged and nothing leaves the screen | AUTO | UiRestylePlayModeTests.Every_Menu_Page_Fits_At_Every_Interface_Size |
| A11 | The camera can be steadied and first or third person chosen | AUTO (setting) / MANUAL (comfort) | UiFlowPlayModeTests; comfort needs a person |
| A12 | Every language page shows its whole text | AUTO | MenuAccessPlayModeTests.Every_Page_In_Every_Language_Has_No_Cut_Off_Text, UiOverflowPlayModeTests (pages, keypads, contract board, lobby, shift and depot HUDs, captions) |
| A13 | Chinese and Russian glyphs are readable | MANUAL | look at docs/img/lang after A12; depends on fonts installed on the PC |
| A14 | Machine translations are correct | MANUAL | native speaker; fr, de, es, pt-BR, zh-Hans, ru are unreviewed |
| A15 | No information is given by colour alone | MANUAL | not audited |
| A16 | No strong flashing | MANUAL | not audited |
| A17 | Readable and playable on a Steam Deck screen | MANUAL | needs the device |
| A18 | The pad sticks can be swapped, and looking up and down can be inverted (mouse and pad) | AUTO (setting and axis choice) / MANUAL (real pad) | KeyRemapTests.The_Sticks_Can_Trade_Places, .Stick_Settings_Are_Off_By_Default_And_Reach_The_Reader; off by default. Not offered: turning a stick into buttons, stick dead-zone or speed settings, inverting left/right |
| A19 | The pad has a "back to the road" button (D-pad down) that can be rebound | AUTO (binding) / MANUAL (real pad) | KeyRemapTests.The_Pad_Has_A_Back_To_The_Road_Button_No_Other_Action_Uses; reading the D-pad axis needs an XInput pad or the Deck. Other pad drivers number that axis differently |

The list is not at 100 percent: the MANUAL items (A06, A18 and A19 on a real pad, A11 comfort, A13 to A17) have not been checked,
and the AUTO items that are Unity tests have not been run since the latest change (they compile; the .NET tests cover only
the HUD and table rules, not key binding).
