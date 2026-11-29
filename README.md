# Rimfluence

A RimWorld mod where your colony runs an influencer house. Colonists stream and record podcasts to build their own audiences. A pawn's audience sets how much silver they earn and how much they are worth. The house also has a shared popularity score that lifts every colonist's mood.

- **RimWorld version:** 1.7. Built and checked against build **1.7.5021**, which runs on Ludeon's .NET 10 runtime. The assembly targets `net10.0` and compiles against `Krafs.Rimworld.Ref 1.7.5021-unstable`.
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
| **Rimfluence tab** | A main-bar button. It shows house popularity, the current colony-wide buff (popularity share and editor share listed separately), the leader, podcast status and house totals. Below that is a table with one row per colonist: followers, current milestone, market-value bonus (silver), a progress bar to the next milestone, silver earned, and live market value. Clicking a name selects the pawn. Hovering over a follower count shows that pawn's Beauty and Social factors and what their next stream would earn. |
| **House leader** | Use *Appoint leader* / *Replace leader* in the tab. The leader is saved by the mod itself, not as an Ideology role. While a leader is appointed, every promotion gives 25% more popularity. If the leader dies or leaves the colony, the post is cleared and you get a message. |
| **House manager desk** (3×1, rotatable) | Job: **Promote the house**. Each completed job raises house popularity. |
| **Editor desk** (3×1, rotatable) | Job: **Edit content**. Each completed job adds a temporary bonus to the house mood buff; better artists add more. The tab shows the bonus, who made the edit, and how long it lasts. |
| **Streamer computer** (3×1, rotatable, 250 W) | Job: **Stream**. Each completed stream gives the pawn followers and pays silver into the colony, placed next to the computer. The silver is based on the pawn's audience when the stream started. There is no cooldown: pawns stream according to their stream schedule, and you can also right-click the computer to order **Stream at streamer computer** at any time. **Set owner** assigns the computer to one colonist, like a bed: only that colonist can stream at it, and their name shows under it. Each colonist can own one computer. |
| **Stream schedule** | In the Rimfluence tab, switch to the *Stream schedule* view and click or drag across a colonist's 24 hours. During those hours (the pawn's local time) they stream back-to-back, overriding their normal schedule. They use their own assigned computer if they have one, otherwise the nearest free, powered unassigned computer. They still eat when hungry and go to bed when very tired. Copy, Paste and Clear buttons work per row. New colonists start with no stream hours. |
| **Podcast** | Recorded at a **table** (any dining table, including modded ones) inside an enclosed room. Use *Record podcast…* in the tab or the *Record podcast* button on a selected table. Pick a host and **any number of guests**; the dialog previews each person's gain and the room's free spots. The episode takes the whole room: everyone takes a **chair at the table** first, then **any other chair in the room**, then a **spot on the floor** of the room, always closest to the table first. The episode pays more silver than all the participants' solo streams together, and each participant gains more followers than from a stream of their own. |
| **Colony buff** | The mood thought "influencer house buzz". Every player colonist gets it, on any map or in a caravan, including colonists with zero followers. |
| **Market value** | 33 follower milestones. Each one raises the pawn's in-game market value by the amount in the table. Only that pawn is affected. |

New Work tab columns: **manage** (Social work) and **edit** (Artistic work). They sit between Art and Crafting. Streaming is not a Work tab job; the stream schedule controls it, and any colonist can be scheduled.

## Installing and building

1. Make the repo folder visible to RimWorld as a mod. You can link it into the game's `Mods` folder from a normal (non-admin) command prompt:
   ```
   mklink /J "<RimWorld>\Mods\Rimfluence" "<path to this repo>"
   ```
   You can also copy the folder there instead.
2. Enable **Rimfluence** in the mod list.

`1.7/Assemblies/Rimfluence.dll` is already built. To rebuild it you need the .NET 10 SDK:

```
dotnet build Source/Rimfluence/Rimfluence.csproj -c Release
```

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

stream gain    = pawn scale × (20 + 1.5 × √F)                         F = own followers at start
podcast gain   = pawn scale × (1.75 × (20 + 1.5 × √F) + 0.5 × √O)     O = other participants' combined followers at start
```

- **Beauty:** higher Beauty gives more followers, up to and including 16. At equal Social, Beauty 17 (or 40) gives exactly the same gain as Beauty 16. Below zero the factor shrinks but never reaches zero.
- **Social:** the mod reads the larger of the game's `Level` and `GetUnclampedLevel()`. Vanilla clamps `Level` at 20, but aptitudes and mods that raise the cap can push the effective level past 20, and gains keep growing with it.
- **Podcast:** each participant's gain is calculated separately, with that pawn's own Beauty, Social and audience. The 1.75 multiplier plus the never-negative cross-audience term make each gain larger than that pawn's own stream gain, however many guests there are. The square root keeps big panels from multiplying gains without limit.
- Followers are stored as a fraction, so small gains are never rounded away. The UI shows whole numbers.

### All tunables

| Area | Value | Default |
|---|---|---|
| Stream | Job duration | 2,500 ticks (1 h) |
| | Cooldown | None. A pawn streams back-to-back during their stream hours |
| Stream schedule | Think priority during stream hours | 9.2: above vanilla work in Work hours (9.0) and meditation (9.0), below eating when hungry (9.5) |
| | Rest floor | Below 30% rest the pawn goes to bed instead of streaming |
| | Default | No stream hours |
| | Silver | 15 + 0.35 × √(followers at stream start), rounded. A 0-follower stream pays **15** |
| | Social XP per tick | 0.06 |
| Podcast | Venue | A table inside an enclosed room. The whole room is used for seating |
| | Participants | 1 host + at least 1 guest, no maximum (limited by free spots in the room) |
| | Recording duration (once everyone is seated) | 2,500 ticks: same as a stream, so the two are directly comparable |
| | Frequency | One finished episode per day, house-wide |
| | Time allowed to get seated | 7,500 ticks (3 h). Then recording starts without guests who haven't arrived; it is cancelled only if the host or every guest is missing |
| | Silver | 1.3 × (sum of every participant's solo-stream silver), using audiences at recording start. It is shared equally in each pawn's *silver earned*, with any remainder going to the host |
| | Follower multiplier / cross-audience factor | 1.75 / 0.5 |
| Scaling | Beauty cap / beauty base | 16 / 1.12 per point |
| | Social factor | 0.4 + 0.08 per level, uncapped |
| House buff | Popularity mood | 6 × P / (P + 1,500): always grows with P, never above +6 |
| | Popularity decay | 4% per day (applied every 250 ticks) |
| Promote the house | Job duration | 2,000 ticks (0.8 h) |
| | Popularity gain | 12 × (0.5 + 0.05 × promoter's Social) × 1.25 with a leader |
| Edit content | Job duration | 3,000 ticks (1.2 h) |
| | Mood bonus | +1 + 0.15 × editor's Artistic, lasts 2 days. A new edit replaces the old bonus |
| | Automatic edit | Only offered when less than 0.5 day of bonus is left. A player-ordered edit always runs |
| Buildings | Streamer computer | 100 steel, 4 components, 3,000 work, 250 W |
| | Manager desk / editor desk | 40 steel + 1 component / 50 steel + 2 components |

### What these values produce

The tables below are output from `BalanceCheck`.

| Followers at start | Stream silver | Stream followers (Beauty 0, Social 6) | Podcast silver (host + 1 guest, both at this audience) | Podcast followers (each) |
|---:|---:|---:|---:|---:|
| 0 | 15 | +17.6 | 39 | +30.8 |
| 1,000 | 26 | +59.3 | 68 | +117.8 |
| 10,000 | 50 | +149.6 | 130 | +305.8 |
| 100,000 | 126 | +435.0 | 327 | +900.4 |
| 1,000,000 | 365 | +1,337.6 | 949 | +2,780.8 |

Day each milestone is reached by a pawn with 4 stream hours a day (4 back-to-back streams); "+ podcasts" adds one episode a day with one guest of equal audience (1 year = 60 days). More stream hours mean faster growth and more silver, at the cost of that pawn's time:

| Pawn | M1 | M5 | M10 | M14 | M16 | M20 | M22 | M25 | M28 | M30 | M33 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Average (Beauty 0, Social 6) | 1 | 2 | 8 | 18 | 28 | 69 | 104 | 181 | 324 | 472 | – |
| Average + podcasts | 1 | 2 | 5 | 12 | 19 | 46 | 69 | 120 | 214 | 311 | 542 |
| Charming (Beauty 2, Social 12) | 1 | 1 | 4 | 10 | 15 | 36 | 54 | 94 | 167 | 244 | 425 |
| Star (Beauty 4, Social 20) | 1 | 1 | 3 | 6 | 8 | 20 | 30 | 51 | 91 | 133 | 231 |
| Star + podcasts | 1 | 1 | 2 | 4 | 6 | 13 | 20 | 34 | 60 | 88 | 152 |

Steady-state house buff with a Social 8 manager and a leader: 4 promotions a day gives about 1,350 popularity (+2.8 mood); 15 a day gives about 5,060 (+4.6 mood). An editor adds +1.0 at Artistic 0, +2.5 at Artistic 10 and +4.0 at Artistic 20.

## Milestone table

There are exactly 33 thresholds, and both thresholds and bonuses strictly increase. The bonus listed is the pawn's **total** market-value bonus at that milestone; it is not added to the previous rows. The highest milestone reached applies, so a podcast that crosses three thresholds at once jumps straight to the third. All bonuses are multiples of 5 because RimWorld rounds market values above 200 to the nearest 5, which keeps the increase exact.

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
| 29 | 1,200,000 | +10,300 | Megastar |
| 30 | 1,700,000 | +12,800 | Megastar |
| 31 | 2,500,000 | +15,900 | Megastar |
| 32 | 3,500,000 | +19,700 | Rim icon |
| 33 | 5,000,000 | +24,400 | Rim icon |

In game, *Milestone table* in the Rimfluence tab shows the same list.

## Testing in game

**Setup**

1. Start a colony with at least 3 colonists.
2. Turn on **Development mode** (Options), then **God mode** in the dev toolbar, so that buildings appear instantly.
3. Open **Architect → Rimfluence** and place a **streamer computer**, a **house manager desk** and an **editor desk**.
4. Give the computer power. For example, in God mode place a solar generator (in daylight) or a wood-fired generator next to it, joined by a power conduit. The computer's inspect pane should not say "no power".
5. In the **Work** tab, enable **manage** and **edit** for the colonists you will test with. RimWorld only allows right-click "Prioritize" orders for enabled work types. Streaming needs no work type.

The dev actions menu has a **Rimfluence** category with these shortcuts: *Run self-check*, *+1,000 followers*, *Jump 3 milestones*, *Reset followers to 0*, *House popularity +500*, *Schedule streaming this hour*, *Reset podcast cooldown*, and *Finish podcast recording in 1 second*.

### One stream

1. Open the Rimfluence tab and hover over a pawn's follower count. The tooltip shows that pawn's Beauty and Social factors, plus the followers and silver their next stream will give.
2. Switch the tab to **Stream schedule**. In that pawn's row, click the hour with the gold outline (their current hour), and optionally the next one or two. Alternatively, select the pawn, right-click the computer and choose **Stream at streamer computer**.
3. The pawn walks to the chair-icon spot in front of the computer. A progress bar runs for 1 in-game hour.
4. When the bar finishes:
   - A message says "*finished a stream: +N followers and S silver*". A 0-follower pawn earns **15 silver**.
   - A silver stack appears beside the computer.
   - In the tab, the pawn's followers, silver earned and progress bar update, and the house totals show 1 stream.
5. If the next hour is also scheduled, the pawn starts another stream straight away; there is no cooldown. Once the scheduled hours are over, they go back to their normal schedule. A stream already in progress finishes first.
6. Paint some stream hours over a vanilla Sleep or Recreation block: the pawn streams instead, unless they are hungry or very tired.
7. **Ownership:** select the computer, click **Set owner** and pick a colonist. Their name appears under the computer. Another colonist with stream hours now ignores it, and a right-click order for them shows "*Cannot stream at streamer computer: Assigned to …*". The owner streams there during their own stream hours. Assigning the same colonist to a second computer releases the first.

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

### Both desk jobs

1. **Promote the house:** right-click the manager desk with a Social-capable pawn and choose **Prioritize promoting the house at house manager desk**. After 0.8 h a message reports "*popularity +X*". In the tab, *Popularity* and *Colony buff* both go up.
2. **Edit content:** right-click the editor desk with an Artistic-capable pawn and choose **Prioritize editing content at editor desk**. After 1.2 h the tab shows *from editing: +N (edited by …, 2 days left)*, and the colony buff goes up by exactly N.
3. Open the **Needs** tab of any colonist: **influencer house buzz** shows the same total as the tab's *Colony buff*.

### Automated checks: rotations, market value, zero-follower buff

Open dev actions → **Rimfluence → Run self-check**. The results appear in a dialog and in the log. The check undoes every change it makes. It needs at least two colonists on the map and a clear 5×5 floor area near one of them.

- **Rotations:** each building is spawned in all four rotations. The check confirms that the interaction spot is outside and next to the building, can be stood on, and can be reached; that the right job is offered there (for the computer, that the pawn can stream there); and that every building covers exactly 3 tiles. Power connections are ignored for this check.
- **Podcast seating:** using a table in a room on the current map, the check confirms that spots run chairs at the table, then other chairs, then floor spots. Every spot must be inside the room, with none on the table and none listed twice. When the room fits all able colonists, each gets a different spot, chairs are taken before floor spots, and the host gets the best seat. Nothing is reserved or moved.
- **Stream schedule:** with no stream hours, or outside them, the schedule never sends the pawn to stream. During a stream hour it outranks scheduled work and hands out a stream job. A computer assigned to someone else is refused, and the pawn's own assigned computer is the one chosen. The check puts the pawn's schedule back afterwards and never changes real assignments.
- **Market value isolation:** one colonist's followers are moved up to 3 milestones. That colonist's market value must rise by exactly the table difference, and no other colonist's value may change.
- **House buff:** a colonist with 0 followers must qualify for the buff, and their actual mood thought must equal the house buff.
- **Rules:** the Beauty cap, Social above 20, a podcast (also with 5 guests) beating each participant's stream, the starting payout, and the highest milestone applying when several are crossed.

You can also check these by hand:

- **Rotations:** place each building while rotating with Q/E. The chair icon follows the front of the texture. Order a job at each rotation.
- **Market value:** use *Jump 3 milestones* on one pawn. In the tab, only that pawn's *Market value* changes. Its info card's market value breakdown lists "*Rimfluence milestone N …: +X*".
- **Zero-follower buff:** use *House popularity +500*, then check the Needs tab of a colonist who has never streamed.

### Save and reload

1. **Leadership:** appoint a leader, save, and reload. The tab shows the same leader. Replace the leader, save, reload, and the replacement stays.
2. **Progression and schedule:** write down one pawn's followers, milestone, bonus, silver earned and stream hours, plus the house totals. Save and reload; every value is the same, and the Stream schedule view shows the same hours. Popularity only changes through decay while time passes.
3. **Stream mid-way:** start a stream and save at about half progress. Reload: the bar continues from the same point. On completion there is one message and one silver stack, and *streams* goes up by 1. Reloading that save again and letting the stream finish also pays once.
4. **Podcast mid-way:** start an episode and save once recording is around 50%. Reload: recording resumes at the same progress and pays once when done.
5. **Completed session pays exactly once:**
   - Run *Finish podcast recording in 1 second*, wait for the "*Podcast episode recorded!*" message, and save right away.
   - Reload. You should get no second message, the silver on the map should not change, and the house totals and the pawns' podcast counts should be the same as before.
   - Do the same with a stream: save right after its completion message, then reload.

## Design notes

- **Market value** is a `StatPart` added to the end of the `MarketValue` and `MarketValueIgnoreHp` stats. It has to be a StatPart because RimWorld's pawn market value path ignores ThingComp stat offsets. Putting it last means health and age factors never scale it, so the bonus is a flat silver amount. Because it is the real stat, it also feeds colony wealth and trade prices.
- **Per-pawn data** (`CompInfluencer`) is added at startup to every humanlike race, vanilla or modded. It holds followers, totals and the stream schedule (a 24-bit hour mask). It is saved with the pawn, so it moves with the pawn between maps and caravans. When an existing save loads, RimWorld rebuilds comps from the def, so mid-save installs work.
- **Stream schedule** is a separate layer from the vanilla Schedule tab. Adding a new vanilla time assignment is not an option: `JobGiver_Work` throws on unknown assignments, and the Schedule tab's paint buttons are hard-coded. Instead, an XML patch adds `JobGiver_StreamOnSchedule` to the colonist need/work priority sorter. Its priority is 0 outside stream hours, so nothing changes for unscheduled pawns.
- **House data** (`GameComponent_Rimfluence`) holds popularity, the leader, the edit bonus, podcast sessions and totals. It is separate from follower counts.
- **Paying exactly once.** Streams pay in a final instant step guarded by a saved `workCompleted` flag; the audience at stream start is saved with the job. Podcasts pay in one place, and the session switches to *Completed* before anything is paid. Only unfinished sessions are saved, so a reload can never replay a payout.
- **The podcast "ritual"** is a dialog plus a multi-pawn session at a table, not an Ideology ritual, so it works without DLC. Seats are worked out when the episode starts (`PodcastSeating`) and saved with each participant, so a reload sends everyone back to the same spot. A guest who leaves, is downed or gets drafted just drops out. If the host leaves, or the table is destroyed, the episode is cancelled for everyone. The *Record podcast* button is added at startup to every table def (surface type *Eat* plus a gather spot), so modded tables work too.

## Repository layout

```
About/                  About.xml, Preview.png
LoadFolders.xml         loads / and 1.7/ on RimWorld 1.7
1.7/Assemblies/         Rimfluence.dll (built)
Defs/                   buildings, jobs, work types, work givers, thought, main button, architect tab
Patches/                adds the stream-schedule job giver to the colonist think tree
Languages/English/      all UI text (Keyed)
Textures/               building textures (4 rotations each), podcast icon
Source/Rimfluence/      mod source; Tuning.cs holds every balance value
Source/BalanceCheck/    offline rule checks and table printer
tools/                  texture generator, translation key checker
```
