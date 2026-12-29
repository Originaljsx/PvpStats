# PvP Tracker Plus
<img src="https://raw.githubusercontent.com/Originaljsx/PvpStats/dev/images/icon_plus.png" width="128" height="128">

A fork of [PvP Tracker](https://github.com/wrath16/PvpStats), SaMo's Dalamud plugin that records your PvP matches in Final Fantasy XIV. It adds replays for Crystalline Conflict, and can share your ranked matches to [ccstats.vercel.app](https://ccstats.vercel.app). The rest is the same as the official plugin.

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
Open a Crystalline Conflict match and go to the **Replay** tab. It shows all ten players on the map with their HP, MP and limit gauge, along with the crystal, medicine kits and arena events.

Scroll to zoom, drag to move the map, and click a player to select them. In the **Timeline** tab, clicking a time opens the replay at that moment.

Only matches you play with this plugin installed have a replay. Each one takes up about 150 KB. To stop recording them, untick **Crystalline Conflict Replay Recording** in Settings > **Performance**. You can also have old replays deleted there, which is off by default.

## Sharing to ccstats
Sharing is off unless you turn it on, and only covers ranked Crystalline Conflict matches from Season 12 on.

1. In Settings > **Website**, tick **Share my ranked Crystalline Conflict matches**.
2. Copy the link it gives you into your Lodestone profile and save the profile.
3. Press **Check**. Nothing is uploaded before this.

The names of all ten players in a shared match are public. You can choose there whether replays, advanced stats and the timeline are included. **Delete my data** turns sharing off and deletes your uploads, but a match that someone else also uploaded stays up.

## Credits
PvP Tracker is made by SaMo ([wrath16/PvpStats](https://github.com/wrath16/PvpStats)).
