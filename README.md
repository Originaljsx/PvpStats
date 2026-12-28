# PvP Tracker Plus
<img src="https://raw.githubusercontent.com/Originaljsx/PvpStats/dev/images/icon_plus.png" width="128" height="128">

An unofficial fork of [PvP Tracker (PvpStats)](https://github.com/wrath16/PvpStats) by SaMo, a Final Fantasy XIV Dalamud plugin for recording PvP match history. It adds a few things for Crystalline Conflict while they wait to be merged into the official plugin. Everything the official plugin does is still here.

## What it adds
* **Match replay**: a top-down replay of every Crystalline Conflict match, with players, HP, MP, shields and limit gauges, the crystal and its progress gauge, a roster, and knockout marks on the time bar. It also shows medicine kits, arena events, and the circles of Mesotes, Advent of Chocobastion and Summon Seraph.
* **Total Shielding and Effective Shielding** on the scoreboard, credited to whoever cast the barrier.
* **Damage Mitigated** on the scoreboard: the damage a player's reductions prevented (Guard, Chiten, Phalanx, Horrid Roar and so on).
* **Effective HP Restored and Healing Reduced** on the scoreboard: healing without the overheal, and how much enemy healing a player's debuffs cut.
* **Defensive cooldowns and crowd control on the timeline**, next to limit breaks and knockouts. Medicine kits and arena events are listed too.
* **MP and Guard on knockouts**: how much MP a player had left when they went down, and whether their Guard was available.

![Scoreboard](https://github.com/user-attachments/assets/94b5af01-56a3-4499-a0ac-bde6d1dba64d)
![Replay](https://github.com/user-attachments/assets/6f8d22ca-f8f7-4925-8e89-55c55360233c)

## Install
You need [XIVLauncher](https://goatcorp.github.io/) with Dalamud enabled.

1. In game, type `/xlsettings` and open the **Experimental** tab.
2. Scroll down to **Custom Plugin Repositories** and paste this into the empty box:
   ```
   https://raw.githubusercontent.com/Originaljsx/PvpStats/dev/repo.json
   ```
3. Click the **+** button on the right, make sure the new line is ticked as enabled, then click **Save and Close**.
4. Type `/xlplugins`, search for **PvP Tracker Plus**, and click **Install**.

It installs next to the official PvP Tracker and does not replace it. The first time it runs it copies your existing match history and settings from the official plugin, then keeps its own database from there on. You can leave the official plugin enabled or turn it off; they do not interfere with each other.

## Updating
New versions show up in `/xlplugins` under **Installed Plugins** like any other plugin. Click **Update** there, or use the **Update plugins** button.

## Usage
* Matches are recorded automatically. Only matches played after you install have the new data.
* `/ccplus` opens the Crystalline Conflict stats window.
* `/flplus` opens the Frontline stats window.
* `/rwplus` opens the Rival Wings stats window.
* `/lastmatchplus` opens the details of the most recent match.
* `/pvpplus` opens the launcher window, and `/pvpplusconfig` the settings.

In a Crystalline Conflict match's details:
* **Scoreboard**: the shielding and mitigation columns. Tick **Advanced** to show them. Hover a number for the breakdown; right-click the header to hide columns.
* **Timeline**: click **Filters** to choose what is listed, including crowd control, Bind and Heavy, and Guard and Purify. The **MP and Guard** checkbox hides the extra text on knockouts. Click a time to open the replay at that moment.
* **Replay**: scroll to zoom, drag to move the map, click a player to select them.

## Website
[ccstats.vercel.app](https://ccstats.vercel.app) has standings, player profiles and match history for ranked Crystalline Conflict. Sharing is off by default.

1. Turn on sharing when the plugin asks, or in Settings > Website.
2. Paste your link into your character's Lodestone profile and save it.
3. Press **Check**. Your ranked matches from this season upload, and new ones upload after each match. You can remove the link once you're verified.

Uploads include advanced stats and the 2D replay. To upload only the default scoreboard, untick **Include advanced stats and 2D replays**. To upload the timeline, graphs and actions as well, tick **Include timeline, graphs and actions**.

All ten players' character names are public. Credit only shows for verified characters. **Delete my data** removes your uploads.

## Good to know
* Shield numbers are estimates. The game only reports shields as a whole percent of max HP, so a single barrier can be off by a few hundred HP; totals even out.
* Damage Mitigated covers direct hits only, not damage over time or attacks that were nullified outright.
* Replays add roughly 150-250 KB per match to the database. Recording can be turned off in the settings.
* Spectated matches are not recorded, and the other known issues of the official plugin apply here too.

## Uninstalling
Remove it in `/xlplugins`. Your official PvP Tracker data is untouched. To remove the custom repository as well, delete its line in `/xlsettings` > Experimental.

## Credits
All of the original plugin is by SaMo ([wrath16/PvpStats](https://github.com/wrath16/PvpStats), MIT licence). The additions here are open as pull requests there.
