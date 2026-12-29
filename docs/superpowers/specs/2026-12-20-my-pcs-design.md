# My PCs: design

**Why:** look after several PCs (your own, or your family's) from one, without walking to each of them.

**Goals**
- Check and optimise several PCs on the same network at the same time. Every list, button and question is on the main PC.
- Optional. Nothing listens, connects or starts with Windows until the user switches it on.
- Everything is done in the app, by someone who doesn't know what an IP address is.

**Non-goals:** PCs in different places (over the internet), seeing the other PC's screen, general remote control, accounts,
other operating systems.

**Must not happen**
- Anything on a PC that its own safety rules would refuse, whatever the main PC asks for.
- A stranger on the network reading from, or changing, a PC.
- A PC being looked after without the person at it being able to see that and stop it.
- The approved Windows permission turning into a way for other programs to become administrator.

**Constraints:** no third-party packages. Windows permission prompts can't be answered from another PC, so each PC needs one
approval in person, when it's set up.

## What people see

- A **My PCs** card on the home screen opens a list: This PC and the others, each with a tick box and its status. Buttons:
  Add a PC, Check ticked PCs, Free up space on ticked PCs (leftover files only). Clicking a PC opens the usual pages for it,
  with its name in the title. Questions name the PC they're about.
- On the PC to be looked after: a switch, **Let another PC look after this one**. Windows asks for permission once, then a
  code appears to type into the main PC. While the main PC is connected, a small window says so, with a Disconnect button.
- The other PC must be on and signed in. Once switched on, the helper starts with Windows.

## Approaches

| Approach | Trade-off |
| --- | --- |
| **The app connects to itself on the other PC (chosen)** | More to build, but the same simple screens and the same safety rules on both PCs. |
| Windows' own remote commands (PowerShell remoting) | Already in Windows, but each PC needs technical setup and shared passwords, and it allows any command at all. |
| An online service in the middle | Works from anywhere, but needs accounts, a paid server and trust in it. |

## How it works (builder's calls)

- **Two roles.** The helper listens on port 47821 on the PC being looked after. The main PC connects to it. PCs find each
  other with a local broadcast; a name or address can be typed instead.
- **PCs that aren't set up yet.** Add a PC also names Windows PCs that don't answer that broadcast, greyed out, with what to
  do on them. Otherwise "nothing found" looks like a fault. It asks in two ways that Windows answers by itself: who shares
  updates (mDNS, `_dosvc._tcp`), and who is in `WORKGROUP` (NetBIOS). Either is enough. PCs with both off aren't listed. The
  names are only shown, never connected to, and anything that isn't a valid PC name is dropped.
- **Trust.** Each PC makes its own certificate, with a private key that Windows keeps and never hands out. All traffic is
  TLS, and each side only accepts certificates it has been paired with. Pairing uses an 8-character one-time code that
  proves both certificates to each other, so a PC in the middle can't join in. A code lasts 10 minutes or 5 wrong tries.
- **No commands, only choices.** The main PC can ask for a fixed set of jobs. To change something it names an item from a
  list the helper sent it, never a file or program. The helper then runs today's code, with all its checks.
- **Permission.** One approved setup step copies the app to `Program Files\Utility Suite`, opens the port to the local
  network for that copy only, and registers a task that runs two jobs as Windows itself: repair Windows, and switch an
  ordinary shared start-up app on or off. The copy is in Program Files because other programs can't change it there.
- Switching off stops the helper and forgets the paired PCs at once, then removes those parts with Windows' permission.
- Extra folders from `ScanRoots.txt` aren't cleaned from another PC.
