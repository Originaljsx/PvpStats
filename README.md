# PvP Tracker Plus
<img src="https://raw.githubusercontent.com/Originaljsx/PvpStats/dev/images/icon_plus.png" width="128" height="128">

A fork of SaMo's [PvP Tracker](https://github.com/wrath16/PvpStats), a Dalamud plugin that records your PvP matches in Final Fantasy XIV. Adds Crystalline Conflict replays and optional sharing of ranked matches to [ccstats.vercel.app](https://ccstats.vercel.app). Everything else is the same as the official plugin.

![Replay](https://github.com/user-attachments/assets/6f8d22ca-f8f7-4925-8e89-55c55360233c)
![Scoreboard](https://github.com/user-attachments/assets/94b5af01-56a3-4499-a0ac-bde6d1dba64d)

## Install
1. In game, open `/xlsettings` and go to the **Experimental** tab.
2. Under **Custom Plugin Repositories**, paste this into the empty box, click **+**, then save:
   ```
   https://raw.githubusercontent.com/Originaljsx/PvpStats/dev/repo.json
   ```
3. Open `/xlplugins`, search for **PvP Tracker Plus** and install it.

If you already use the official plugin, your match history and settings are copied over the first time this one runs. After that each plugin keeps its own, and you can have both installed.

## Commands
| Command | Opens |
|---|---|
| `/ccplus` | Crystalline Conflict stats |
| `/flplus` | Frontline stats |
| `/rwplus` | Rival Wings stats |
| `/lastmatchplus` | Your last match |
| `/pvpplus` | Launcher |
| `/pvpplusconfig` | Settings |

## Replays
Open a Crystalline Conflict match and go to the **Replay** tab. It shows all ten players on the map with their HP, MP and limit gauge, along with the crystal, medicine kits and arena events. Buffs like Guard and any crowd control show as icons with the seconds left. The player list also shows whether Guard is up, or the seconds until it is.

**2D** shows the real arena from above and **Simple 2D** the game's map. Scroll to zoom, drag to move, and click a player to select them. In the **Timeline** tab, clicking a time opens the replay at that moment.

Matches only have a replay if you played them with this plugin installed. Replays are about 150 KB each. To turn recording off, untick **Crystalline Conflict Replay Recording** in Settings > **Performance**. There is also an option to delete old replays, off by default.

## Sharing to ccstats
Sharing is off by default and only covers ranked Crystalline Conflict matches from Season 12 on.

1. In Settings > **Website**, tick **Share my ranked Crystalline Conflict matches**.
2. Copy the link it gives you into your Lodestone profile and save the profile.
3. Press **Check**. Nothing is uploaded before this. If your character is hidden from the Lodestone search, a box appears where you can paste the link to its Lodestone page.

The names of all ten players in a shared match are public. You can choose whether replays, advanced stats and the timeline are included. **Delete my data** turns sharing off and deletes your uploads, but a match that someone else also uploaded stays up.

## Credits
PvP Tracker is made by SaMo ([wrath16/PvpStats](https://github.com/wrath16/PvpStats)).
