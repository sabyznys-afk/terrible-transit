# Steam setup (I01 / I02): what the owner has to do

**Status: the Steam adapter has never run against Steam.** It compiles against Unity's reference DLLs and is tested with a
fake native layer and on a machine without the Steam library. No SDK, `steam_api64.dll` or App ID is in this repository.
Until every step under "What only a real test can prove" is observed, treat Steam support as not working.

## 1. Get the App ID and the SDK (account steps, only you can do them)

1. Register as a Steamworks partner, pay the app fee and create the app. Note the App ID. **Do not put it in the repository.**
2. Download the Steamworks SDK from the partner site. Use **1.61 or later** (older SDKs need a `RequestCurrentStats` call
   before achievements work, and the adapter does not make it).

## 2. Check the native declarations before the first run

The declarations in `Game/Assets/Scripts/Steam/SteamworksNative.cs` were written from knowledge of the SDK headers and are
**unverified**. Compare them with `sdk/public/steam/steam_api_flat.h` and `steam_api.h`:

- `SteamAPI_InitFlat` (result 0 = OK, 1024-byte error message), `SteamAPI_Shutdown`, `SteamAPI_RunCallbacks`
- the interface accessors and their version numbers: `SteamAPI_SteamUser_v023`, `SteamAPI_SteamFriends_v018` or `_v017`,
  `SteamAPI_SteamUserStats_v013`, `SteamAPI_SteamRemoteStorage_v016`
- the parameter and return types of every `SteamAPI_ISteam...` function in the file

A newer SDK may export a higher version number. The symptom is offline play with the reason
"this steam_api64 has no ISteam... version the game knows"; add the new accessor to the list in `Init`.
The reason is in `PlatformService.Problem`; the game does not show or log it yet, so read it with a debugger.
A wrong name on any other function is quieter: the service catches the error and the feature silently does nothing.

## 3. Add the library

1. Copy `sdk/redistributable_bin/win64/steam_api64.dll` to `Game/Assets/Plugins/x86_64/steam_api64.dll`.
2. In the Unity Inspector enable it for the Editor and Standalone, Windows x86_64 only.
3. It is listed in `.gitignore`. If CI or the build runner needs it, supply it there, not in git.

Windows 64-bit only. On Linux or macOS the library has another name, so the game stays offline.

## 4. App ID for development (outside the repository)

- Editor: create `Game/steam_appid.txt` containing only the App ID. It is listed in `.gitignore`.
- A build started by double click: put the same file next to the `.exe`.
- A build started from the Steam client needs no file. **Do not ship `steam_appid.txt` in a depot.**
- Steam must be running, signed in with an account that owns the app.

## 5. Turn Steam on

Add `TT_STEAM` to Project Settings > Player > Scripting Define Symbols (Windows, Mac, Linux). Without it nothing registers
with `SteamBackends.Factory` and the Steam library is never loaded. Removing the define turns Steam off again. Only a normally
played game starts Steam: tests, the demo build, smoke and picture runs keep the platform in memory.

Do not add your uncommitted `TerribleTransit.Steamworks` prototype next to this adapter: two places would initialise Steam,
and the prototype keeps achievements in memory only.

## 6. Steam Cloud

In Steamworks > Cloud set a byte quota and a file count, then publish. The game writes the company save `company.ttsave`,
plus one `company.ttsave.*.bak` copy when a conflict is settled; nothing removes those, so allow room for several files of the
save's size. The adapter uses the `ISteamRemoteStorage` API, so **do not also configure
Auto-Cloud** for the game's folders. The player's Steam Cloud setting is honoured.

## 7. Achievements

Create these 50 in Steamworks > Stats & Achievements. The **API Name must equal the id** exactly. Each needs an unlocked and a
locked icon. Publish the changes afterwards; unpublished achievements do not exist for the game. The list, names and
thresholds are still a proposal (DR-0011): confirm them first, because renaming an id after release loses players' unlocks.
Other languages are in `Game/Assets/UI/Localization/Tables/` under the same `ach.<id>` keys. Not every achievement can be
earned yet: some facts are not reported by the game (DR-0011).

| # | API Name | Display name | Description |
|---|---|---|---|
| 1 | `first_shift` | First Shift | Finish your first shift. |
| 2 | `shifts_10` | Regular | Finish {0} shifts. |
| 3 | `shifts_50` | Veteran Driver | Finish {0} shifts. |
| 4 | `shifts_200` | Part of the Furniture | Finish {0} shifts. |
| 5 | `five_stars` | Perfect Shift | Earn {0} stars in one shift. |
| 6 | `streak_5` | On a Roll | Earn 4 stars or more on {0} shifts in a row. |
| 7 | `streak_15` | Unstoppable | Earn 4 stars or more on {0} shifts in a row. |
| 8 | `nobody_left_behind` | Nobody Left Behind | Deliver 10 passengers or more, lose none, and earn 4 stars. |
| 9 | `full_bus_day` | Full Bus Day | Deliver {0} passengers in one shift. |
| 10 | `every_stop` | Every Single Stop | Serve every stop on the route and earn 3 stars. |
| 11 | `time_to_spare` | Time to Spare | Finish with {0} seconds left and earn 4 stars. |
| 12 | `dented_not_dead` | Dented, Not Dead | Finish a shift with the bus at {0} percent damage or more and still earn 3 stars. |
| 13 | `spotless_bus` | Spotless | Finish with no bus damage, survive 3 events and earn 4 stars. |
| 14 | `first_thousand` | First Thousand | Hold {0} in cash. |
| 15 | `ten_thousand` | Ten Thousand | Hold {0} in cash. |
| 16 | `hundred_thousand` | Hundred Thousand | Hold {0} in cash. |
| 17 | `big_fare_day` | Big Fare Day | Earn {0} in fares in one shift. |
| 18 | `lifetime_fares` | Lifetime Earner | Collect {0} in fares over your career. |
| 19 | `rank_3` | Rank 3 | Reach company rank {0}. |
| 20 | `rank_6` | Rank 6 | Reach company rank {0}. |
| 21 | `rank_10` | Top of the Company | Reach company rank {0}. |
| 22 | `chaos_cap` | Chaos Pays, Up to a Point | Hit the chaos bonus cap on a fare. |
| 23 | `chaos_stamps` | Stamp Collector | Hold {0} chaos stamps. |
| 24 | `first_upgrade` | First Upgrade | Buy your first upgrade. |
| 25 | `upgrades_10` | Tinkerer | Buy {0} upgrades. |
| 26 | `second_bus` | Fleet of Two | Own {0} buses. |
| 27 | `stations_3` | Hands On | Use {0} different kinds of bus station. |
| 28 | `all_stations` | Every Station Manned | Use {0} different kinds of bus station. |
| 29 | `first_event` | Something Happened | Live through your first event. |
| 30 | `events_25` | Trouble Magnet | Live through {0} events. |
| 31 | `event_collector` | Event Collector | See {0} different kinds of event. |
| 32 | `event_master` | Seen It All | See {0} different kinds of event. |
| 33 | `calm_under_fire` | Calm Under Fire | Survive {0} events in one shift and still earn 4 stars. |
| 34 | `meet_the_crowd` | Meet the Crowd | Deliver {0} different kinds of passenger. |
| 35 | `vip_first` | Very Important Passenger | Deliver a VIP. |
| 36 | `vip_25` | Red Carpet Service | Deliver {0} VIPs. |
| 37 | `level_1` | Level 1 Done | Pass level {0}. |
| 38 | `level_5` | Level 5 Done | Pass level {0}. |
| 39 | `level_10` | Halfway There | Pass level {0}. |
| 40 | `level_20` | Campaign Complete | Pass level {0}. |
| 41 | `free_mode` | Free at Last | Unlock free mode. |
| 42 | `first_try_10` | First Try | Pass {0} levels on the first attempt. |
| 43 | `stubborn` | Stubborn | Attempt a single level {0} times. |
| 44 | `stage_1` | Company Stage 1 | Reach company stage {0}. |
| 45 | `stage_3` | Company Stage 3 | Reach company stage {0}. |
| 46 | `back_on_the_bus` | Back on the Bus | Rejoin a shift that is already running. |
| 47 | `survived_the_drop` | Survived the Drop | Finish a shift after a recovery and earn 3 stars. |
| 48 | `recoveries_10` | Always Reconnecting | Recover from {0} dropped connections. |
| 49 | `full_crew` | Full House | Finish a shift with a crew of {0} and earn 3 stars. |
| 50 | `helping_hand` | Helping Hand | Assist your crew {0} times. |

## What only a real Steam test can prove

Do these on a Windows PC with your App ID and record what you saw.

1. The DLL loads and every declared function binds; `PlatformService.State` is `Online` and the persona name is right.
2. Unlocking an achievement shows the Steam notification and is still there after a restart and on the partner site.
   The adapter reports success when the client accepts `StoreStats`; it does not wait for `UserStatsStored_t`.
3. Unlocks earned with Steam closed arrive at the next start with Steam open.
4. Rich presence: the `status` value appears in "View Game Info" (it will not appear in the friends list, see below).
5. Cloud: save on PC A, continue on PC B; then change both offline and check that the game asks instead of overwriting.
6. Steam offline mode, and Steam quit while the game runs: no crash, no lost save.
7. Entering and leaving Play mode repeatedly in the editor, and quitting a build: no hang, Steam stops showing "In-Game".
   (The editor can keep showing it until Unity is closed.)
8. A build without the DLL and with `TT_STEAM` starts and plays offline.
9. An IL2CPP build, if you ship one.

## Still missing (not part of this work)

- **Lobby** (`ISteamMatchmaking`): creating, inviting and joining. `CreateJoinTicket` returns nothing with Steam, and the
  service answers "no ticket". Join by address still works as before.
- **Invites.** A launch with `+connect_lobby <id>` is turned into a `steam-lobby:<id>` ticket and held until something
  subscribes to `JoinRequested`. Nothing in the game subscribes yet, and the session layer refuses that ticket. An invite
  accepted while the game is running is not received (needs `GameLobbyJoinRequested_t` callback dispatch).
- **Networking / relay transport** (Steam Networking Sockets and Datagram Relay). The game still uses its own UDP transport.
- **Steam Input** and controller glyphs.
- **Rich presence in the friends list**: needs localisation tokens in Steamworks and a `steam_display` key set by the game.
- **Timeline** markers: the adapter ignores them.
- `SteamAPI_RestartAppIfNecessary` / ownership check, the overlay, Steam stats, voice, and depot upload (SteamPipe).
