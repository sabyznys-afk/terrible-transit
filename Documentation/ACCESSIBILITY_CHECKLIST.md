# Accessibility QA checklist (F05)

No checklist existed in Documentation; this one is written from the F05 task, feature F-136 and the settings in the game.
Status words: AUTO = a test checks it (the test has to be run; writing it is not a pass), MANUAL = a person has to check it,
NOT MET = the game does not do it yet.

| ID | Item | Status | Check |
|----|------|--------|-------|
| A01 | Title, garage, route select, settings and lobby work with a pad alone | AUTO | MenuAccessPlayModeTests.Garage_And_Route_Select_Work_By_Pad_Alone, UiFlowPlayModeTests |
| A02 | A network address can be typed without a keyboard | AUTO | MenuAccessPlayModeTests.Join_Address_Can_Be_Typed_By_Pad_Alone |
| A03 | The player's name can be typed without a keyboard | NOT MET | the name field needs a keyboard; a default name is used otherwise |
| A04 | Station, seat, bag, PA, genre, rest, help, view, ladder and gear actions can be rebound | AUTO | MenuAccessPlayModeTests.Keys_Can_Be_Rebound_And_The_Game_Follows (one action end to end), KeyBindingsTests |
| A05 | Walking, steering, throttle, brake, menu keys and station numbers can be rebound | NOT MET | these keys and axes are fixed |
| A06 | A pad button can be assigned to an action on the Controls page | MANUAL | needs a real pad |
| A07 | On-screen key help follows the rebound keys | NOT MET | help strings name the default keys; only the depot prompt follows |
| A08 | Game sounds have captions that can be switched on | AUTO | MenuAccessPlayModeTests.Captions_Show_Sounds_Only_When_Switched_On, SubtitleCaptionsTests |
| A09 | Spoken lines have subtitles | NOT APPLICABLE YET | the game has no voice lines |
| A10 | The interface can be enlarged and nothing leaves the screen | AUTO | UiRestylePlayModeTests.Every_Menu_Page_Fits_At_Every_Interface_Size |
| A11 | The camera can be steadied and first or third person chosen | AUTO (setting) / MANUAL (comfort) | UiFlowPlayModeTests; comfort needs a person |
| A12 | Every language page shows its whole text | AUTO | MenuAccessPlayModeTests.Every_Page_In_Every_Language_Has_No_Cut_Off_Text |
| A13 | Chinese and Russian glyphs are readable | MANUAL | look at docs/img/lang after A12; depends on fonts installed on the PC |
| A14 | Machine translations are correct | MANUAL | native speaker; fr, de, es, pt-BR, zh-Hans, ru are unreviewed |
| A15 | No information is given by colour alone | MANUAL | not audited |
| A16 | No strong flashing | MANUAL | not audited |
| A17 | Readable and playable on a Steam Deck screen | MANUAL | needs the device |

The list is not at 100 percent: A03, A05 and A07 are not met and the MANUAL items have not been checked.
