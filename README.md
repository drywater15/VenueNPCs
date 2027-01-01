# Venue NPCs

NPC management plugin for your FFXIV venue. NPCs that greet people at the door or just stand there looking imposing, each with a role you make up yourself, plus a menu, staff profiles and a chatroom.

Repurposing for personal usage is fine, but please ensure the inclusion of others so every possible person can enjoy themselves.

Please do not repost without explicit permission.

| Plugin | Who it's for | Command |
|---|---|---|
| Venue Admin Tablet | venue owners and managers | `/vata` |
| Venue Guest Tablet | everyone else | `/vgta` |

You only need one of the two; having both enabled will simply disable the guest tablet.

## Install

1. In game, type `/xlsettings` and open the **Experimental** tab.
2. Under **Custom Plugin Repositories**, paste this, press the **+** and then save:
   ```
   https://raw.githubusercontent.com/drywater15/VenueNPCs/main/repo.json
   ```
3. Type `/xlplugins`, search for `Venue`, and install the tablet you need.

## Guests

1. Get the `.venue` file from the venue. That's the 'chip'.
2. `/vgta` > **Chips** > **From a file**, pick it, then **Insert**.
3. Walk into the venue.

If the venue has a server, the chip updates itself while you're inside. That server can see your IP address, same as any website. Don't want that? **Eject** the chip: you keep the last version and it stops connecting until you insert it again.

## Chatroom

It stays locked until the venue has a server (see below), and you have to be inside the venue with the corresponding venue chip inserted.

- Other people see your character name when you write something.
- The chat is wiped every day at 15:00 UTC, same time as the daily reset. Only the last 150 messages are kept.
- Right click a message to copy it or to hide that person. Owners can also delete messages and mute people until the reset.
- Owners have a flexible blacklist alongside chat controls such as slowing chat down, muting users and temporarily closing chat under **Share > Chat rules**. Guests cannot see the word list.
- Write in whatever language you like. Japanese, Korean, Chinese, Cyrillic, Greek, Thai, Arabic, Hebrew, Inuktitut and more show up properly.
- Names come from people's own tablets, so they can be faked, however badges cannot be faked. Both Owner and Staff badges are checked by the server.
- Owners give out staff badges by right clicking a message. They serve no function aside from acting as a flair.

## Owners: live updates

This is optional. Without a server you just send people a new `.venue` file when something changes.

With one, you press **Publish** and everybody's tablet updates, and the chatroom opens. You host it yourself on Cloudflare's free plan, so nobody shares a limit with other venues. The admin tablet does the setup for you, and **Share > Manual** has help for when something goes wrong.

> [!WARNING]
> **Don't use anything personal for this.** Make a separate email for your venue, without your real name, birthday or anything else about you in it, and don't use your everyday accounts. Cloudflare can turn the first part of your email into your server's address, and that address is inside every `.venue` file you hand out. Don't stream or share your screen while setting it up either.

1. Make a free [Cloudflare](https://dash.cloudflare.com/sign-up) account and confirm the email they send you; a domain is not needed.
2. Stand in your venue and open **Share > Server** in the admin tablet. Press **Open the key page**. Everything is filled in already, so just continue, create the token and copy it.
3. Paste it into the tablet and press **Set up my server**. The tablet creates the server and publishes your venue.
4. Save the `.venue` file again under **Share > Files** and hand that one out. Older chips don't know about your server yet.

The key goes to Cloudflare only and the tablet doesn't save it. It can change every Worker on your Cloudflare account though, so don't show it to anyone. You can [delete it](https://dash.cloudflare.com/profile/api-tokens) once you're done.

**Already used a personal email?** On Cloudflare, open **Workers & Pages** and press **Change** next to **Your subdomain**, and pick something neutral. Then press **Set up again** in the tablet, save the `.venue` file again and hand out the new one. Old files still have the old address in them.

When a new version needs a newer server, the tablet tells you and updates it the same way.

<details>
<summary>I'd rather do it by hand</summary>

1. Make a [GitHub account](https://github.com/signup) with a neutral name and [keep your email private](https://github.com/settings/emails). Cloudflare puts a copy of the server script there.
2. In the admin tablet: **Share > Manual > By hand > Copy owner code**.
3. Press this and allow GitHub. If there's a field called `OWNER`, paste the owner code there. Leave the rest as it is.

   [![Deploy to Cloudflare](https://deploy.workers.cloudflare.com/button)](https://deploy.workers.cloudflare.com/?url=https://github.com/drywater15/VenueNPCs/tree/main/server)
4. No such field? On Cloudflare, open the server, go to **Settings > Variables and Secrets** and add a **Secret** called `OWNER` with your owner code.
5. Copy the address (ends in `workers.dev`) into **Share > Server**, press **Test connection**, then **Publish now**.

To update it later, replace `src/index.js` in your copy with [this one](server/src/index.js).

</details>

**The owner code is fine to share. The owner key (`.venuekey`) is not.** Whoever has the key and its password can edit your venue. Keep a backup of it, and never upload it here or paste it into Cloudflare.

## Mods on NPCs

Owners with a server can send an NPC's mods along: **Crew > the NPC > Mods > Save mods for this NPC**. The tablet collects the files that NPC wears, shows the size and uploads them to the owner's own server once you confirm.

- Guests are asked before anything is downloaded. They need Penumbra, but don't have to be synced with anyone. The files are only used for that NPC.
- The limit is 400 MB per venue unless you change it, up to 10 GB. Cloudflare's free plan has room for about 1 GB per server.
- Only send mods whose creators are fine with it.

## Privacy

- Everyone with your chip can read your venue's name, menu, profiles and links, so keep real names, private links and personal pictures out of them.
- The tablet hides your server's address on screen and in logs, but somebody who looks for it can still find it. That's why it shouldn't have your name in it.
- A venue's server sees the IP address of its guests while they're inside, same as any website.

## Clarification

- NPCs are client-sided.
- Mods are only sent if the owner chooses to (see above). Otherwise guests need to get them through their own sync.
- The server script is in [`server`](server) if you want to see what it does.