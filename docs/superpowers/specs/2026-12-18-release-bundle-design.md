# Release bundle: design

**Why:** someone who has never seen this repository should get from a link to a running app in about a minute.

**Goals**
- One download, `UtilitySuite.zip`, holding only `UtilitySuite.exe`, the five Windows display files it needs, and
  `READ ME FIRST.txt`.
- Runs on 64-bit Windows 10 or 11 with nothing else installed.
- Every change to the app that reaches `master` publishes a new numbered release by itself.
- `releases/latest/download/UtilitySuite.zip` always gives the newest one.

**Non-goals:** an installer, code signing, automatic updates inside the app, packaging the command-line tools.

**Must not happen:** a broken build replacing a working download. Nothing is published unless the safety checks and a
real launch of the packaged app both pass.

**Constraints:** no third-party packages or third-party GitHub actions. The repository must be public for outsiders to
download; the owner changes that.

**Changed while building:** the display files were going to be packed inside the `.exe`. .NET would then unpack them into
the user's Temp folder, where any program could swap them before the app uses them as administrator. They stay beside
the `.exe` instead.

## Approaches

| Approach | Trade-off |
| --- | --- |
| **GitHub builds on every push, .NET included (chosen)** | Larger download, but nothing to install and nothing to remember. |
| GitHub builds, .NET not included | About 1 MB, but each user must first find and install the .NET Desktop Runtime. |
| Upload from the owner's PC | No workflow, but releases go stale when someone forgets. |

## Left to the builder

- Versions are `1.0.<workflow run number>`. Older releases stay available.
- Changes only to `.md` files or `docs/` don't publish.
