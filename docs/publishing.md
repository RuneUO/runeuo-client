# Publish to the Rune UO portal

Back to the [README](../README.md).

RuneUO is the portal's official client. The launcher installs it once and starts it with the game files of each server set to use it. Each publish replaces that platform's whole client on the portal: files the new build dropped stop reaching players too.

To publish, open Actions → **Publish to portal** → Run workflow on `main`, pick the platforms (all three by default) and optionally a version (four numbers; empty means `1.1.1.<run number>`). The workflow builds each platform and uploads its release zip to the portal. Only collaborators with write access can run it.

The workflow authenticates with the portal's client publish token, which publishes the client and nothing else. An admin makes it in the portal, in Admin → Launcher → RuneUO client → Publish token; it is shown once. It lives in the `portal` environment (Settings → Environments → portal):

| Name | Kind | Value |
|---|---|---|
| `RUNE_PORTAL_URL` | variable | the portal, e.g. `https://play.example.com` |
| `RUNE_PORTAL_TOKEN` | secret | the client publish token |

The workflow only publishes `main`, and the environment only admits `main`, so a workflow edited on another branch never sees the token. Regenerating or revoking the token in the portal stops the old one at once. An admin can also upload a release zip by hand from the portal, in Admin → Launcher → RuneUO client.
