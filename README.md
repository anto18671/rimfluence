# Rimfluence

A RimWorld mod where your colony runs an influencer house. Colonists stream and record podcasts to build their own audiences. A pawn's audience sets how much silver they earn and how much they are worth. The house also has a shared popularity score that lifts every colonist's mood, and a leader who keeps it up by working through the house's ticket inbox.

- **RimWorld version:** 1.6 and 1.7. Both versions load the same Defs, patches, textures and translations; only the assembly differs, and both assemblies are built from the same source.
  - **1.7:** built and checked against build **1.7.5021**, which runs on Ludeon's .NET 10 runtime. The assembly in `1.7/Assemblies` targets `net10.0` and compiles against `Krafs.Rimworld.Ref 1.7.5021-unstable`.
  - **1.6:** the assembly in `1.6/Assemblies` targets `net472` (Unity's Mono runtime) and compiles against `Krafs.Rimworld.Ref 1.6.4871`, the last 1.6 build.
- **Dependencies:** none. No DLC, no Harmony, and no Ideology. The house leader and the podcast work without Ideology.

## Contents

- [Features](#features)
- [Installing and building](#installing-and-building)
- [Balance values](#balance-values)
- [Milestone table](#milestone-table)
- [Testing in game](#testing-in-game)
- [Design notes](#design-notes)
- [Repository layout](#repository-layout)

## Features

| Feature | What it does |
|---|---|
| **Rimfluence tab** | A main-bar button. It shows house popularity, the current colony-wide buff (popularity share and editor share listed separately), the leader, the ticket inbox, podcast status and house totals. Below that are three views. **Influencers** is a table with one row per colonist: followers, current milestone, market-value bonus (silver), a progress bar to the next milestone, silver earned, and live market value. Clicking a name selects the pawn, and hovering over a follower count shows that pawn's Beauty and Social factors and what their next stream would earn. **Schedule** sets Stream and Edit hours. **Tickets** is the leader's inbox. |
| **House leader** | Use *Appoint leader* / *Replace leader* in the tab. The leader is saved by the mod itself, not as an Ideology role. **Only the leader can work at the house manager desk.** Tickets arrive only while there is a leader. The tab warns you if the leader is incapable of managing or has Managing turned off in the Work tab. If the leader dies or leaves the colony, the post is cleared and you get a message. |
| **House manager desk** (3×1, rotatable) | Job: **Handle ticket**, for the house leader only. Other colonists are refused ("*only the house leader (…) works at this desk*"). The leader's name shows under the desk, its inspect pane shows the next ticket, and its **Ticket inbox** button opens the Tickets view. |
| **Editor desk** (3×1, rotatable) | Job: **Edit content**. Each completed job adds a temporary bonus to the house mood buff; better artists add more. The tab shows the bonus, who made the edit, and how long it lasts. Colonists edit during the **Edit hours** of their schedule, and you can right-click the desk to order **Edit content at editor desk** at any time. **Set owner** assigns the desk to one colonist, like the computer. Each colonist can own one editor desk (and, separately, one computer). |
| **Streamer computer** (3×1, rotatable, 250 W) | Job: **Stream**. Each completed stream gives the pawn followers and pays silver into the colony, placed next to the computer. The silver is based on the pawn's audience when the stream started. There is no cooldown: pawns stream during the **Stream hours** of their schedule, and you can also right-click the computer to order **Stream at streamer computer** at any time. **Set owner** assigns the computer to one colonist, like a bed: only that colonist can stream at it, and their name shows under it. Each colonist can own one computer. |
| **Schedule** | In the Rimfluence tab, switch to the *Schedule* view, pick a brush (**Stream**, **Edit** or **Off**), then click or drag across a colonist's 24 hours. During Stream hours (the pawn's local time) they stream back-to-back at their own computer, or the nearest free, powered unassigned one. During Edit hours they edit back-to-back at their own editor desk, or the nearest free unassigned one. Both override the normal schedule, but colonists still eat when hungry and go to bed when very tired. Copy, Paste and Clear buttons work per row. New colonists start with an empty schedule. |
| **House tickets** | While the house has a leader and at least one manager desk, tickets arrive about four times a day (at most 8 waiting): **fan mail**, **press interviews**, **sponsorship offers** (silver), **collab requests** (followers for one named colonist), **shout-out swaps** (followers for every colonist), **merch drops** (silver from the colonists' combined audience), **media training** (Social XP for the leader), **award nominations** (a big popularity boost for popular houses), and two threats: **PR crises** and **troll campaigns** against one named colonist. Each has a deadline. The leader handles them at the manager desk through the Managing work type, pinned tickets first, then the one that expires soonest. Rewards grow with the leader's Social. In the Tickets view you can **Pin** or **Dismiss** a ticket and see recent results. An expired ticket is simply lost, but a PR crisis that expires, or is dismissed, costs 10% of popularity, and a troll campaign that expires, or is dismissed, costs its target 5% of their followers. Sponsorships, merch drops, threats and award nominations only start once the house has some popularity. |
| **Podcast** | Recorded at a **table** (any dining table, including modded ones) inside an enclosed room. Use *Record podcast…* in the tab or the *Record podcast* button on a selected table. Pick a host and **any number of guests**; the dialog previews each person's gain and the room's free spots. The episode takes the whole room: everyone takes a **chair at the table** first, then **any other chair in the room**, then a **spot on the floor** of the room, always closest to the table first. The episode pays more silver than all the participants' solo streams together, and each participant gains more followers than from a stream of their own. |
| **Influencer join offer** | From day 20, the storyteller can rarely send a travelling influencer's request to join. The letter shows their existing audience of 500 to 10,000 followers. You have one day to accept or decline. If accepted, they walk in as a colonist and keep those followers. The same settlement has at least 60 days between natural offers. |
| **Colony buff** | The mood thought "influencer house buzz". Every player colonist gets it, on any map or in a caravan, including colonists with zero followers. |
| **Market value** | A pawn's followers gradually raise their in-game market value. The 33 milestones show the bonus at specific follower counts. |

New Work tab column: **manage** (Social work), between Art and Crafting. Only the house leader ever gets work from it; it sets how high the leader puts the ticket inbox among their other jobs. Streaming and editing are not Work tab jobs: the Rimfluence schedule controls them, and any colonist who is able can be scheduled. Editing needs Sight, Manipulation and Artistic work.

## Installing and building

All work happens in this repo. The game's `Mods\rimfluence` folder is only an output: `tools/deploy.py` fills it with the game files and nothing else.

> **Never copy, link or junction the repo itself into `Mods`, and never edit, build or run tools inside the `Mods` folder.** RimWorld's Workshop uploader sends everything in the mod folder and ignores `.gitignore`. A copy of the repo would upload `.git`, the source, and `.exe` files from the BalanceCheck build. Steam removed the Workshop item once after an upload like that.

1. Build (both assemblies are already built and committed, so only after changing C#). The one project builds both: `net10.0` into `1.7/Assemblies` and `net472` into `1.6/Assemblies`. You need the .NET 10 SDK, even for the 1.6 assembly, because restore checks every target framework:
   ```
   dotnet build Source/Rimfluence/Rimfluence.csproj -c Release
   ```
2. With RimWorld closed, copy the game files into the `Mods` folder (the path is `MOD_DIR` at the top of the script):
   ```
   python tools/deploy.py
   ```
   It clears that folder, copies `About/`, `1.6/`, `1.7/`, `Defs/`, `Languages/`, `Patches/`, `Textures/`, `LoadFolders.xml` and `LICENSE`, and leaves the `Assets.zip*` files that RimWorld 1.7 generates there. It stops without changing anything if the repo has a file type the game doesn't use, a DLL other than the two `Rimfluence.dll`s, or no `About/PublishedFileId.txt`.
3. Enable **Rimfluence** in the mod list. `LoadFolders.xml` makes RimWorld load the assembly for its version.

### Publishing to the Workshop

1. Build if you changed C#, run the checks below, then run `python tools/deploy.py`.
2. In RimWorld, upload from the mod list. `About/PublishedFileId.txt` (committed, item `3848324068`) makes the upload update the existing item instead of creating a new one.
3. If the page text changed, paste `Steam/WorkshopDescription.bbcode` into the item's description on Steam.

Checks you can run without the game:

```
dotnet run --project Source/BalanceCheck     # checks the design rules, prints the tables below (needs .NET 8+)
python tools/check_keys.py                   # every translation key exists with the right placeholder count
python tools/make_textures.py                # rebuilds every texture and About/Preview.png (needs Pillow)
```

## Balance values

Every number lives in [`Source/Rimfluence/Tuning.cs`](Source/Rimfluence/Tuning.cs), and the formulas are in [`Formulas.cs`](Source/Rimfluence/Formulas.cs). Neither file references the game, so `BalanceCheck` compiles them as they are. The only exceptions are building costs and the computer's power draw, which are in the building XML.

Time units: 2,500 ticks = 1 in-game hour, 60,000 ticks = 1 day.

### Follower gain: one rule for every source

```
pawn scale     = beauty factor × social factor
beauty factor  = 1.12 ^ min(Beauty, 16)          Beauty = the pawn's PawnBeauty stat
social factor  = 0.4 + 0.08 × Social             Social = effective level, no Rimfluence cap

stream gain    = 0.6 × pawn scale × (20 + 1.5 × √F)                         F = own followers at start
podcast gain   = 0.6 × pawn scale × (1.75 × (20 + 1.5 × √F) + 0.5 × √O)     O = other participants' combined followers at start
```

- **Beauty:** higher Beauty gives more followers, up to and including 16. At equal Social, Beauty 17 (or 40) gives exactly the same gain as Beauty 16. Below zero the factor shrinks but never reaches zero.
- **Social:** the mod reads the larger of the game's `Level` and `GetUnclampedLevel()`. Vanilla clamps `Level` at 20, but aptitudes and mods that raise the cap can push the effective level past 20, and gains keep growing with it.
- **Podcast:** each participant's gain is calculated separately, with that pawn's own Beauty, Social and audience. The 1.75 multiplier plus the never-negative cross-audience term make each gain larger than that pawn's own stream gain, however many guests there are. The square root keeps big panels from multiplying gains without limit.
- Followers are stored as a fraction, so small gains are never rounded away. The UI shows whole numbers.

### All tunables

| Area | Value | Default |
|---|---|---|
| Stream | Job duration | 2,500 ticks (1 h) |
| | Cooldown | None. A pawn streams back-to-back during their Stream hours |
| | Silver | 15 + 0.4 × √(followers at stream start), rounded. A 0-follower stream pays **15** |
| | Social XP per tick | 0.06 |
| Schedule | Hours | Each local hour is Off, Stream or Edit |
| | Think priority during Stream or Edit hours | 9.2: above vanilla work in Work hours (9.0) and meditation (9.0), below eating when hungry (9.5) |
| | Rest floor | Below 30% rest the pawn goes to bed instead |
| | Default | Empty schedule |
| Podcast | Venue | A table inside an enclosed room. The whole room is used for seating |
| | Participants | 1 host + at least 1 guest, no maximum (limited by free spots in the room) |
| | Recording duration (once everyone is seated) | 2,500 ticks: same as a stream, so the two are directly comparable |
| | Frequency | One finished episode per day, house-wide |
| | Time allowed to get seated | 7,500 ticks (3 h). Then recording starts without guests who haven't arrived; it is cancelled only if the host or every guest is missing |
| | Silver | 1.3 × (sum of every participant's solo-stream silver), using audiences at recording start. It is shared equally in each pawn's *silver earned*, with any remainder going to the host |
| | Follower multiplier / cross-audience factor | 1.75 / 0.5 |
| Scaling | Beauty cap / beauty base | 16 / 1.12 per point |
| | Social factor | 0.4 + 0.08 per level, uncapped |
| | Follower gain multiplier | 0.6 for streams, podcasts and collabs |
| House buff | Popularity mood | 6 × P / (P + 1,500): always grows with P, never above +6 |
| | Popularity decay | 4% per day (applied every 250 ticks) |
| House tickets | Arrival | On average every 0.25 day (about 4 a day), only with a leader and a manager desk; none while 8 are waiting |
| | Who handles them | The house leader only, at a manager desk, through the Managing work type. Pinned first, then soonest to expire. A ticket being worked on never expires |
| | Leader factor | 0.5 + 0.05 × leader's Social, uncapped. Every popularity and silver reward is multiplied by it |
| | Kinds | See the ticket table below |
| | Sponsorship silver | (40 + 0.05 × popularity) × leader factor, rounded, placed at the desk |
| | Collab followers | One stream's worth for the named colonist, using their own Beauty, Social and audience |
| | Ignored PR crisis | −10% popularity (also when dismissed) |
| | Shout-out swap followers | A quarter of a stream's worth for every colonist, each using their own Beauty, Social and audience |
| | Merch silver | (20 + 0.1 × √(every colonist's followers added together)) × leader factor, rounded, placed at the desk |
| | Ignored troll campaign | The named colonist loses 5% of their followers (also when dismissed). Trolls only target colonists with followers, more often the bigger ones |
| | Media training | 3,000 Social XP for the leader (their passion and the daily learning limit apply) |
| | Social XP per tick | 0.05 |
| Edit content | Job duration | 3,000 ticks (1.2 h). Repeats back-to-back during Edit hours |
| | Mood bonus | +1 + 0.15 × editor's Artistic, lasts 2 days. The latest edit sets the bonus and restarts the 2 days |
| Buildings | Streamer computer | 100 steel, 4 components, 3,000 work, 250 W |
| | Manager desk / editor desk | 40 steel + 1 component / 50 steel + 2 components |

### What these values produce

The tables below are output from `BalanceCheck`.

| Followers at start | Stream silver | Stream followers (Beauty 0, Social 6) | Podcast silver (host + 1 guest, both at this audience) | Podcast followers (each) |
|---:|---:|---:|---:|---:|
| 0 | 15 | +10.6 | 39 | +18.5 |
| 1,000 | 28 | +35.6 | 72 | +70.7 |
| 10,000 | 55 | +89.8 | 143 | +183.5 |
| 100,000 | 141 | +261.0 | 368 | +540.3 |
| 1,000,000 | 415 | +802.6 | 1,079 | +1,668.5 |

Day each milestone is reached by a pawn with 4 stream hours a day (4 back-to-back streams); "+ podcasts" adds one episode a day with one guest of equal audience (1 year = 60 days). More stream hours mean faster growth and more silver, at the cost of that pawn's time:

| Pawn | M1 | M5 | M10 | M14 | M16 | M20 | M22 | M25 | M28 | M30 | M33 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Average (Beauty 0, Social 6) | 1 | 3 | 12 | 30 | 46 | 114 | 174 | 301 | 539 | – | – |
| Average + podcasts | 1 | 3 | 8 | 20 | 31 | 76 | 115 | 199 | 356 | 518 | – |
| Charming (Beauty 2, Social 12) | 1 | 2 | 7 | 16 | 24 | 59 | 90 | 156 | 278 | 406 | 707 |
| Star (Beauty 4, Social 20) | 1 | 1 | 4 | 9 | 13 | 33 | 49 | 85 | 151 | 220 | 384 |
| Star + podcasts | 1 | 1 | 3 | 6 | 9 | 22 | 33 | 56 | 100 | 146 | 253 |

House tickets, with rewards for a leader with Social 8:

| Ticket | Share | Work | Deadline | Popularity | Also | Appears from popularity |
|---|---:|---:|---:|---:|---|---:|
| Fan mail | 18% | 0.3 h | 48 h | +13.5 | | 0 |
| Press interview | 12% | 1.0 h | 36 h | +54 | | 0 |
| Sponsorship offer | 12% | 0.8 h | 24 h | +13.5 | silver: 59 at popularity 500, 104 at 1,500, 171 at 3,000 | 100 |
| Collab request | 12% | 0.6 h | 48 h | +9 | one stream's worth of followers for one colonist | 0 |
| PR crisis | 6% | 0.8 h | 24 h | +22.5 | ignored: −10% popularity | 300 |
| Shout-out swap | 12% | 0.5 h | 48 h | +9 | a quarter of a stream's worth of followers for every colonist | 0 |
| Merch drop | 12% | 0.8 h | 24 h | +9 | silver: 27 at 10,000 combined followers, 108 at 1 million, 219 at 5 million | 200 |
| Troll campaign | 6% | 0.6 h | 24 h | +13.5 | ignored: one colonist loses 5% of their followers | 500 |
| Award nomination | 6% | 2.0 h | 72 h | +108 | | 1,500 |
| Media training | 6% | 1.0 h | 48 h | +4.5 | 3,000 Social XP for the leader | 0 |

A leader who handles every ticket spends about 3.0 h a day at the desk. Steady-state house buff when every ticket is handled:

| Leader Social | Popularity per ticket (avg) | Popularity per day | Steady-state popularity | Popularity mood |
|---:|---:|---:|---:|---:|
| 0 | +12.4 | +49 | 1,235 | +2.7 |
| 8 | +22.2 | +89 | 2,223 | +3.6 |
| 20 | +37.1 | +148 | 3,705 | +4.3 |

An editor adds +1.0 at Artistic 0, +2.5 at Artistic 10 and +4.0 at Artistic 20. One Edit hour a day is enough to keep the bonus running.

## Milestone table

Each of the 33 milestones shows the pawn's **total** market-value bonus at that follower count. The bonus rises proportionally between milestones, starting at zero and rounding to the nearest 5 silver to match RimWorld's market-value rounding above 200. It caps at +30,000 silver at 5 million followers.

| # | Followers | Total market value bonus (silver) | Tier |
|---:|---:|---:|---|
| 1 | 50 | +25 | Newcomer |
| 2 | 75 | +30 | Newcomer |
| 3 | 100 | +40 | Newcomer |
| 4 | 150 | +50 | Newcomer |
| 5 | 200 | +60 | Up-and-comer |
| 6 | 300 | +75 | Up-and-comer |
| 7 | 450 | +90 | Up-and-comer |
| 8 | 600 | +110 | Up-and-comer |
| 9 | 900 | +140 | Micro-influencer |
| 10 | 1,250 | +175 | Micro-influencer |
| 11 | 1,800 | +215 | Micro-influencer |
| 12 | 2,500 | +265 | Micro-influencer |
| 13 | 3,750 | +330 | Micro-influencer |
| 14 | 5,000 | +410 | Influencer |
| 15 | 7,500 | +510 | Influencer |
| 16 | 10,000 | +630 | Influencer |
| 17 | 15,000 | +780 | Influencer |
| 18 | 22,500 | +970 | Influencer |
| 19 | 32,500 | +1,200 | Rising star |
| 20 | 47,500 | +1,500 | Rising star |
| 21 | 65,000 | +1,850 | Rising star |
| 22 | 100,000 | +2,300 | Rising star |
| 23 | 135,000 | +2,850 | Rising star |
| 24 | 200,000 | +3,500 | Celebrity |
| 25 | 275,000 | +4,350 | Celebrity |
| 26 | 400,000 | +5,400 | Celebrity |
| 27 | 575,000 | +6,700 | Celebrity |
| 28 | 825,000 | +8,300 | Celebrity |
| 29 | 1,200,000 | +10,800 | Megastar |
| 30 | 1,700,000 | +13,950 | Megastar |
| 31 | 2,500,000 | +18,150 | Megastar |
| 32 | 3,500,000 | +23,300 | Rim icon |
| 33 | 5,000,000 | +30,000 | Rim icon |

In game, *Milestone table* in the Rimfluence tab shows the same list.

## Testing in game

**Setup**

1. Start a colony with at least 3 colonists.
2. Turn on **Development mode** (Options), then **God mode** in the dev toolbar, so that buildings appear instantly.
3. Open **Architect → Production** and place a **streamer computer**, a **house manager desk** and an **editor desk**.
4. Give the computer power. For example, in God mode place a solar generator (in daylight) or a wood-fired generator next to it, joined by a power conduit. The computer's inspect pane should not say "no power".
5. In the Rimfluence tab, click **Appoint leader** and pick a colonist who can do Social work. In the **Work** tab, make sure **manage** is enabled for that leader. Streaming and editing need no work type.

The dev actions menu has a **Rimfluence** category with these shortcuts: *Run self-check*, *+1,000 followers*, *Jump 3 milestones*, *Reset followers to 0*, *House popularity +500*, *Schedule streaming this hour*, *Schedule editing this hour*, *Add house ticket…*, *Expire all house tickets*, *Reset podcast cooldown*, and *Finish podcast recording in 1 second*.

### Influencer join offer

1. On the colony map, use **Do incident** in the dev actions and select `Rimfluence_InfluencerJoin`.
2. Note the follower count in the letter, then save and reload. Accept the offer and check that the new colonist has that count in the Rimfluence tab.
3. Trigger another offer and decline it. Trigger one more and let a day pass. In each case, the offer closes and nobody joins. Each offer rolls its own starting audience.

### One stream

1. Open the Rimfluence tab and hover over a pawn's follower count. The tooltip shows that pawn's Beauty and Social factors, plus the followers and silver their next stream will give.
2. Switch the tab to **Schedule** and pick the **Stream** brush. In that pawn's row, click the hour with the gold outline (their current hour), and optionally the next one or two. Alternatively, select the pawn, right-click the computer and choose **Stream at streamer computer**.
3. The pawn walks to the chair-icon spot in front of the computer. A progress bar runs for 1 in-game hour.
4. When the bar finishes:
   - A message says "*finished a stream: +N followers and S silver*". A 0-follower pawn earns **15 silver**.
   - A silver stack appears beside the computer.
   - In the tab, the pawn's followers, silver earned and progress bar update, and the house totals show 1 stream.
5. If the next hour is also scheduled, the pawn starts another stream straight away; there is no cooldown. Once the scheduled hours are over, they go back to their normal schedule. A stream already in progress finishes first.
6. Paint some stream hours over a vanilla Sleep or Recreation block: the pawn streams instead, unless they are hungry or very tired.
7. **Ownership:** select the computer, click **Set owner** and pick a colonist. Their name appears under the computer. Another colonist with Stream hours now ignores it, and a right-click order for them shows "*Cannot stream at streamer computer: Assigned to …*". The owner streams there during their own Stream hours. Assigning the same colonist to a second computer releases the first.

### One podcast

1. Build a room (walls, a door and a roof) with a dining table and a few chairs around it. A couple of extra chairs elsewhere in the room help with the next steps.
2. Select the table and click **Record podcast**, or click **Record podcast…** in the Rimfluence tab and pick the table.
3. Pick a host, then tick guests in the list (*All* ticks everyone available). The dialog shows:
   - the room's free spots: chairs at the table, other chairs, standing spots;
   - each guest's podcast gain next to their solo-stream gain;
   - the host's gain;
   - the episode's silver next to what all their solo streams would pay.

   Podcast numbers are always higher.
4. Click **Record episode**. The host takes the best chair at the table. Guests fill the remaining chairs at the table, then the other chairs in the room, then the floor nearest the table, and everyone sits facing the table. Recording starts once everyone is in place, and a progress bar runs over the table for 1 hour.
5. Tick more guests than there are chairs: the extra guests stand in the room. Tick more guests than the room can hold: the dialog says "*not enough room …*".
6. When it finishes, a message lists every participant's gain and the silver earned. One silver payout appears by the table, the tab shows *Last episode: … with N guest(s), paid N silver*, and the podcast line counts down 1 day to the next episode.
7. Draft one guest during recording: that guest drops out and the others carry on. Draft the host: the episode is cancelled for everyone, and nothing is paid.
8. A table outdoors, or in an unroofed area, is refused with "*the table must be inside an enclosed room*".

### House leader and tickets

1. Before you appoint a leader, the manager desk shows *No leader* under it, and the tab says "*Tickets: appoint a leader to start receiving them*".
2. Appoint a leader. Their name appears under the manager desk. Use *Add house ticket…* → *Interview* (or wait: about four tickets arrive a day). A message says "*New house ticket: Press interview (due in …)*", and the desk's **Ticket inbox (1)** button and the tab's **Tickets (1)** view list it with its reward, work time and deadline.
3. The leader goes to the desk on their own when Managing comes up in their work, or you can right-click the desk with the leader selected and choose **Prioritize handling tickets at house manager desk**. A progress bar runs for the ticket's work time. The inspect pane says *Working on: Press interview*.
4. When it finishes, a message reports "*… handled a ticket (Press interview): +N popularity*". *Popularity* and *Colony buff* go up, the ticket leaves the inbox, and it shows under *Recent*.
5. **Leader only:** right-click the desk with any other colonist selected. The menu says "*Cannot handle tickets at house manager desk: Only the house leader (…) works at this desk*", and other colonists never go there on their own.
6. **Order:** add a Fan mail and an Interview ticket. The one that expires soonest is handled first (gold in the list). Click **Pin** on the other one: it moves to the top and is handled next.
7. **Sponsorship:** use *House popularity +500*, then add a Sponsorship ticket. Handling it places silver at the desk's chair spot; the amount matches the reward column.
8. **Collab:** add a Collab ticket. It names a colonist; handling it gives that colonist the followers shown in the reward column.
9. **PR crisis:** with popularity above 300, add a Crisis ticket. A warning message appears. Click **Dismiss** on it (the tooltip warns you): popularity drops by 10% right away. Add another one and use *Expire all house tickets*: it costs 10% too. Other kinds just disappear when they expire.
10. **Troll campaign:** with popularity above 500 and a colonist who has followers, add a Troll ticket. A warning names the target. Click **Dismiss** (the tooltip names the loss): the target loses 5% of their followers right away. If the target leaves the colony first, the ticket is withdrawn with no loss.
11. **Shout-out swap:** add a Shoutout ticket. Handling it gives every colonist followers; the total matches the reward column.
12. **Merch drop:** add a Merch ticket. Handling it places silver at the desk's chair spot; the amount matches the reward column and grows with the colonists' combined followers.
13. **Media training:** add a MediaTraining ticket. Handling it raises the leader's Social XP (check the skill bar before and after).

### Editing

1. **Edit content:** in the Schedule view, pick the **Edit** brush and paint the current hour for a colonist who can do Artistic work, or right-click the editor desk and choose **Edit content at editor desk**. After 1.2 h the tab shows *from editing: +N (edited by …, 2 days left)*, and the colony buff goes up by exactly N. While the Edit hour lasts, the colonist starts another edit right away.
2. **Ownership:** select the editor desk, click **Set owner** and pick a colonist. Their name shows under the desk, other colonists with Edit hours ignore it, and their right-click order shows "*Cannot edit content at editor desk: Assigned to …*". A colonist who is incapable of artistic work cannot be assigned.
3. Paint Stream and Edit hours in the same row: each hour holds one or the other, never both.
4. Open the **Needs** tab of any colonist: **influencer house buzz** shows the same total as the tab's *Colony buff*.

### Automated checks: rotations, market value, zero-follower buff

Open dev actions → **Rimfluence → Run self-check**. The results appear in a dialog and in the log. The check undoes every change it makes. It needs at least two colonists on the map and a clear 5×5 floor area near one of them. For the duration of the check it makes the tester the leader and adds test tickets; both are put back.

- **Rotations:** each building is spawned in all four rotations. The check confirms that the interaction spot is outside and next to the building, can be stood on, and can be reached; that the right job is offered there (for the computer and editor desk, that the pawn can use them; for the manager desk, that the leader is given a ticket job); and that every building covers exactly 3 tiles. Power connections are ignored for this check.
- **Podcast seating:** using a table in a room on the current map, the check confirms that spots run chairs at the table, then other chairs, then floor spots. Every spot must be inside the room, with none on the table and none listed twice. When the room fits all able colonists, each gets a different spot, chairs are taken before floor spots, and the host gets the best seat. Nothing is reserved or moved.
- **House manager desk and tickets:** a colonist who is not the leader is refused with a reason and never gets the job on their own; with an empty inbox the leader gets nothing; the leader takes the ticket that expires soonest, and a pinned ticket before any unpinned one.
- **Schedule, Stream and Edit hours:** with an empty schedule, or outside those hours, the pawn is never sent. During a Stream (Edit) hour the schedule outranks scheduled work and hands out a stream (edit) job. A computer or editor desk assigned to someone else is refused, and the pawn's own one is chosen. The check puts the pawn's schedule back afterwards and never changes real assignments.
- **Market value isolation** moves one colonist up to three milestones. Their market value must rise by the difference between their starting bonus and their new milestone bonus, while other colonists keep their original values.
- **House buff:** a colonist with 0 followers must qualify for the buff, and their actual mood thought must equal the house buff.
- **Rules:** the Beauty cap, Social above 20, a podcast (also with 5 guests) beating each participant's stream, the starting payout, the highest milestone applying when several are crossed, every ticket helping (more with a more social leader), and no threats, sponsorships, merch drops or award nominations for a brand-new house.

You can also check these by hand:

- **Rotations:** place each building while rotating with Q/E. The chair icon follows the front of the texture. Order a job at each rotation.
- For **market value**, use *+1,000 followers* or *Jump 3 milestones* on one pawn. The tab shows the pawn's new *Market value*, and the info card's market value breakdown shows how much silver their Rimfluence followers add.
- **Zero-follower buff:** use *House popularity +500*, then check the Needs tab of a colonist who has never streamed.

### Save and reload

1. **Leadership:** appoint a leader, save, and reload. The tab shows the same leader. Replace the leader, save, reload, and the replacement stays.
2. **Progression and schedule:** write down one pawn's followers, milestone, bonus, silver earned, Stream and Edit hours, plus the house totals. Save and reload; every value is the same, and the Schedule view shows the same hours. Popularity only changes through decay while time passes.
3. **Stream mid-way:** start a stream and save at about half progress. Reload: the bar continues from the same point. On completion there is one silver payout, and *streams* goes up by 1. Reloading that save again and letting the stream finish also pays once.
4. **Tickets:** with a few tickets in the inbox (one pinned), save and reload. The same tickets, deadlines and pin are there. Save while the leader is halfway through a ticket: after reloading they finish the same ticket, and it pays once.
5. **Podcast mid-way:** start an episode and save once recording is around 50%. Reload: recording resumes at the same progress and pays once when done.
6. **Completed session pays exactly once:**
   - Run *Finish podcast recording in 1 second*, wait for the "*Podcast episode recorded!*" message, and save right away.
   - Reload. You should get no second message, the silver on the map should not change, and the house totals and the pawns' podcast counts should be the same as before.
   - Repeat with a stream by saving as soon as it pays out, and with a ticket by saving right after its completion message. Reload each save and verify that neither pays again.

## Design notes

- **Market value** is a `StatPart` added to the end of the `MarketValue` and `MarketValueIgnoreHp` stats. It has to be a StatPart because RimWorld's pawn market value path ignores ThingComp stat offsets. Putting it last means health and age factors never scale it, so the bonus is a flat silver amount. Because it is the real stat, it also feeds colony wealth and trade prices.
- **Per-pawn data** (`CompInfluencer`) is added at startup to every humanlike race, vanilla or modded. It holds followers, totals and the schedule (two 24-bit hour masks, Stream and Edit, never overlapping). It is saved with the pawn, so it moves with the pawn between maps and caravans. When an existing save loads, RimWorld rebuilds comps from the def, so mid-save installs work.
- **The Rimfluence schedule** is a separate layer from the vanilla Schedule tab. Adding a new vanilla time assignment is not an option: `JobGiver_Work` throws on unknown assignments, and the Schedule tab's paint buttons are hard-coded. Instead, an XML patch adds `JobGiver_RimfluenceSchedule` to the colonist need/work priority sorter. Its priority is 0 outside Stream and Edit hours, so nothing changes for unscheduled pawns.
- **Ownership** of the computer and the editor desk uses the vanilla assign comp (`CompAssignableToPawn_Station`): the *Set owner* dialog, the name under the building, and saving all come from the game. Each colonist can own one of each.
- **House data** (`GameComponent_Rimfluence`) holds popularity, the leader, the edit bonus, the ticket inbox and its recent log, podcast sessions and totals. It is separate from follower counts.
- **Tickets** are the leader's to-do list. The work giver hands the job only to the leader, and only when the inbox has something in it; a right-click order by anyone else gets a reason instead. The ticket is picked when the job starts and saved with it.
- **Paying exactly once.** Streams pay in a final instant step guarded by a saved `workCompleted` flag; the audience at stream start is saved with the job. Tickets leave the inbox before their reward is paid. Podcasts pay in one place, and the session switches to *Completed* before anything is paid. Only unfinished sessions are saved, so a reload can never replay a payout.
- **The podcast "ritual"** is a dialog plus a multi-pawn session at a table, not an Ideology ritual, so it works without DLC. Seats are worked out when the episode starts (`PodcastSeating`) and saved with each participant, so a reload sends everyone back to the same spot. A guest who leaves, is downed or gets drafted just drops out. If the host leaves, or the table is destroyed, the episode is cancelled for everyone. The *Record podcast* button is added at startup to every table def (surface type *Eat* plus a gather spot), so modded tables work too.

## Repository layout

```
About/                  About.xml, Preview.png, PublishedFileId.txt (Workshop item id)
LoadFolders.xml         loads / plus 1.6/ or 1.7/, matching the game version
1.6/Assemblies/         Rimfluence.dll for RimWorld 1.6 (built, net472)
1.7/Assemblies/         Rimfluence.dll for RimWorld 1.7 (built, net10.0)
Defs/                   buildings, jobs, work types, work givers, thought, main button
Patches/                adds the schedule job giver to the colonist think tree
Languages/English/      all UI text (Keyed)
Textures/               building textures (4 rotations each), podcast and ticket icons
Source/Rimfluence/      mod source; Tuning.cs holds every balance value
Source/BalanceCheck/    offline rule checks and table printer
Steam/                  Workshop page description (BBCode, pasted into Steam by hand)
tools/                  deploy script (game files only, into RimWorld's Mods folder), texture generator, translation key checker
```
