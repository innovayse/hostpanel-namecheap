# Hostpanel Namecheap plugin

[Hostpanel](https://github.com/innovayse/hostpanel) |
[Documentation](https://hostpanel.innovayse.com/docs/)

Owned and published by Innovayse. The [Namecheap](https://www.namecheap.com) domain registrar for [Hostpanel](https://github.com/innovayse/hostpanel), as an installable registrar plugin. It is the Namecheap provider that was built into the host, moved into its own package. It is built only against the published [`Hostpanel.Sdk`](https://www.nuget.org/packages/Hostpanel.Sdk) package (pinned to 3.6.0) and does not reference the host.

## What it does

The plugin implements `IRegistrarOperationsPlugin` and the three optional interfaces the host provider supported: `IRegistrarEmailForwardingPlugin`, `IRegistrarDnsManagementPlugin` and `IRegistrarWhoisPlugin`. It lists the capabilities `registrarOperations`, `registrarEmailForwarding`, `registrarDnsManagement` and `registrarWhois`. One plugin serves one Namecheap account: the host hands each call the account it saved, and every request goes out through the host's `IPanelTransport`, so the host's address guard, timeouts and no retry rule apply.

| Operation | How |
|---|---|
| Availability | `namecheap.domains.check`. A premium name is reported as not available, because an order for it needs its price. |
| Register | Asks the account's list first: a name the account already holds is answered as already applied and is not bought again. Then `namecheap.domains.create`. A purchase counts only when Namecheap confirms it with `Registered="true"`. A refusal as "unavailable" is checked against the account once more, because an order whose answer was lost makes its own retry look unavailable. The expiry is read from the account's list. |
| Transfer in | Looks for the domain and for a transfer already in progress first, then `namecheap.domains.transfer.create` for one year. A code with special characters is sent base64 encoded, as Namecheap asks. The order is answered as still being worked on, so the host polls. |
| Renew | Reads the expiry first. A domain whose expiry is already at or past the held expiry plus the years is answered as already applied and is not renewed again. Then `namecheap.domains.renew`. |
| Check an order | A held domain is active. A transfer in progress keeps the host polling, and a cancelled one is refused. |
| Registrar lock, outgoing transfer | `namecheap.domains.setRegistrarLock`, after reading the state. Preparing an outgoing transfer unlocks the domain. |
| Privacy | Reads the subscription of the domain, then switches it with `namecheap.whoisguard.enable` or `disable`. Switching on forwards privacy mail to the registrant's address, which Namecheap requires. |
| Contact | Reads and replaces the registrant contact. Namecheap takes four roles and the host holds one contact, so it is sent for every role. An unchanged contact is not sent again. |
| Nameservers | `namecheap.domains.dns.setCustom`, after comparing with the current list. |
| DNS records | `getHosts` and `setHosts`. Namecheap replaces the whole zone on a write, so a change reads the zone, edits the list in memory and writes it back, keeping every record it did not touch, including types the SDK has no value for (CAA, URL redirects). Nothing is written when the zone cannot be read. |
| DNS management | Switching on delegates the domain to Namecheap's nameservers (`setDefault`). Namecheap has no call that switches it off, so that is answered as not supported. |
| Email forwarding | `getEmailForwarding` and `setEmailForwarding`, with the same read, edit and write back. Forwarding has no switch: it is on when rules exist and works only for a domain on Namecheap's own nameservers. |
| WHOIS | The record of a domain the account holds, from `getInfo` and `getContacts`. Namecheap's API has no lookup for other names, so those are answered as not found. |
| Price list | `namecheap.users.getPricing`. Prices are read exactly as written, with the invariant culture and no rounding, for periods in years. A price that cannot be read stops the list. |
| Test connection | `namecheap.domains.getList` for one page. The domain count is the account count. Connected, authentication failed (an authentication error number), not configured (no user or key saved) or unreachable. |
| Auto renewal, authorization code, cancel transfer | Not supported: Namecheap's published API has no such command. |

A refusal, a domain the account does not hold and an operation Namecheap does not have are outcomes. The plugin throws only when it does not know what happened: the request failed, the answer was not Namecheap's XML, a purchase was not confirmed, or a zone could not be read as written. Namecheap's own sentence, the API key, the authorization code and the contact never appear in a result, a log line or an exception message. The log carries command names and error numbers.

## Install

1. Download `namecheap-<version>.zip` and its `.sha256` file from the plugin page on the plugin marketplace or from the GitHub release. Check the download: `sha256sum -c namecheap-<version>.zip.sha256`.
2. Make the server trust the signing key published with the release. Add the public key under `PluginSigning:OperatorKeys`, then restart.
3. In the admin panel open **Plugins**, upload the zip, then restart the server from the banner.
4. Open **Integrations**, find Namecheap and enable it, then save the account settings below.

### Settings

The host maps these onto the `RegistrarConnection` it hands to every call. The keys are the ones the built in provider stored its values under, so a saved account carries over under the same plugin id.

| Key | Type | Required | Meaning |
|---|---|---|---|
| `api_username` | text | yes | The API user name of the Namecheap account. |
| `api_key` | secret | yes | The API key. Stored encrypted. |
| `client_ip` | text | yes | The IPv4 address of the server as it is allow-listed for the API in the Namecheap account. |
| `api_url` | url | no | Leave empty for the live API. Only an https address is accepted. |
| `test_mode` | boolean | no | Use the sandbox API. The live API is never called in test mode. |

### Changes from the built in provider

Operators and the host change in these ways when a domain moves from the provider built into the host to this plugin.

Settings and connection:

* **Settings.** The host wide `Namecheap` section (`ApiUser`, `ApiKey`, `ClientIp`, `ApiUrl`, `Sandbox`) is gone. The account is saved as the settings above. `Sandbox` is the `test_mode` setting and now selects the sandbox address; `ApiUrl` is optional and defaults to the live API.
* **Address.** A saved address must be https and carry no user information, query or fragment. In test mode the live address is refused.
* **Not configured.** An account without a user or a key refuses every operation as access denied, the availability check included (the built in provider threw for it), and sends nothing.
* **Network.** Requests go through the host's transport. The built in client retried read commands by itself; the transport never repeats a request, so a failed read throws and the host retries.
* **Logs.** The built in provider logged Namecheap's own refusal sentence. The plugin logs the command and the error number only.
* **XML.** Answers are read with `DtdProcessing.Prohibit` and a size limit.

Outcomes and error numbers:

* **Outcomes.** A refusal is a `RegistrarRefusalReason`, not a failed result with a `REGISTRAR_*` code, and a domain the account does not hold is not found.
* **Error numbers follow Namecheap's published list.** `2019166` is "domain not found" and is read so for everything except a purchase, where it is still read as too little balance, as the built in provider did (the list names no insufficient funds number). `2030280` is "TLD not supported in API" and is no longer read as "domain unavailable"; unavailable is `3019166` and `4019166`. `2011170` is a promotion code error and is no longer read as an invalid authorization code, so `EppCodeInvalid` is never answered.

Purchases:

* **Register.** The domain is sent as `DomainName` (the documented parameter) instead of `SLD` and `TLD`. The reference to keep is the domain name, not Namecheap's domain id, because it must stay the same across a retry, and later calls address the domain by name anyway. The expiry is read from the account's list instead of being computed as now plus the years. A premium name is not available. A period outside 1 to 10 years is refused before anything is sent. The auto renewal option is ignored.
* **Transfer.** `Years=1` and `WGenable` are sent (the built in provider omitted them). A transfer in progress or a held domain is found first. An accepted transfer is answered as still being worked on.
* **Renew.** The expiry is read first and a repeat is answered as already applied. A domain Namecheap does not hold is not found.

Settings of a domain:

* **Auto renewal and authorization code.** The built in provider sent `namecheap.domains.setAutoRenew` and `namecheap.domains.getEPPCode`, which are not in Namecheap's published API. Both are answered as not supported, and so is cancelling a transfer, as before.
* **Privacy.** Switching on sends the registrant's address as the forwarding address; the built in provider sent an empty one, which Namecheap refuses. A domain without a subscription cannot be switched on (reason `Other`) and is already off.
* **Contact.** An unchanged contact is not sent again, and an incomplete contact is refused as `ContactInvalid` before anything is sent.
* **Nameservers, lock.** The state is read first, so a repeat is answered as already applied. A list that is empty or has a blank entry is refused.

DNS, forwarding and WHOIS:

* **DNS records.** The built in provider looked for `host` elements, but Namecheap sends `Host`, so it read an empty zone and an add, change or delete wrote a zone holding only that record. The plugin reads the zone correctly and keeps records of every type. A record is found by its id or by type, host and value, not by position. SRV records, a time to live outside 60 to 60000 and an MX record without a priority are refused. A record with no readable time to live throws instead of being written back with a default.
* **DNS management.** Switching off was a success without a call; it is now not supported when the domain is on Namecheap's nameservers and already applied when it is not.
* **Email forwarding.** Switching on was a success without a call; it is now already applied for a domain on Namecheap's nameservers and refused for any other. A source given as a whole address is reduced to its mailbox. Adding a rule for a mailbox that has one replaces it, as before.
* **WHOIS.** The built in provider read attributes Namecheap does not send, so it answered "Namecheap", an empty registrant and the earliest and latest possible dates. The plugin reads the dates and the registrant from `getInfo` and `getContacts`, answers not found for a name the account does not hold, and throws when the dates are missing.

Additions:

* **Price list.** The built in provider answered an empty list. The plugin reads the price list.
* **Connection test.** New: it was not part of the built in provider.
* **Order check.** The built in provider assumed an expiry of a year from now when Namecheap gave none; the plugin answers none.

### Moving from the built in provider

This plugin does not remove the built in provider from the host. The host drops its provider in a separate change, and the list of everything that change must delete is in [docs/host-removal.md](docs/host-removal.md).

## Host version

`minHostVersion` in `plugin.json` is `0.4.0`, the value the other Hostpanel plugins carry. It must be raised to the first host version that loads registrar plugins (`IRegistrarOperationsPlugin`) once there is one. The host does not load them yet, so this plugin does nothing on a host today.

## Develop

Needs the .NET 8 SDK and nothing else: no Hostpanel checkout, no running host and no Namecheap account. Namecheap is replaced by a fake account at the HTTP boundary, behind the transport, in the tests.

```bash
dotnet build -c Release
dotnet test -c Release --no-build
```

Layout:

```text
src/Innovayse.Hostpanel.Plugins.Namecheap/         the plugin project: Domain, Application, Infrastructure
tests/Innovayse.Hostpanel.Plugins.Namecheap.Tests/ tests that mirror the layers, plus the SDK contract checks and the architecture test
plugin.json                                        manifest version 2
assets/icon.svg                                    the plugin icon named by "icon" in plugin.json (plain SVG, no script or external reference)
screenshots/                                       the cover and the screenshots the marketplace shows (WebP, 1600 by 1000), shipped in the package
design/                                            the editable SVG sources of the images (not packaged)
docs/host-removal.md                               what the host must delete when it drops its built in provider
scripts/package.sh                                 stages the folder that is signed and zipped
rules/                                             the house rules, read them before a change
.github/workflows/                                 ci.yml and release.yml
```

Dependencies point inward only: Infrastructure uses Application and Domain, Application uses Domain. See [CONTRIBUTING.md](CONTRIBUTING.md) and [rules/README.md](rules/README.md).

## Signing and release

1. Bump `version` in `plugin.json` and `Version` in `src/Innovayse.Hostpanel.Plugins.Namecheap/Innovayse.Hostpanel.Plugins.Namecheap.csproj` (a test fails when they differ) and add a `CHANGELOG.md` section headed `## [X.Y.Z]` with at least 10 characters of notes: the file ships inside the package and the release stops without it.
2. Merge, then push a tag `v<version>` that equals the manifest version.
3. `release.yml` builds and tests without any secret, then a second job in the protected `release` environment signs the staged folder (the plugin assembly, `plugin.json`, `CHANGELOG.md`, `assets/icon.svg`, `screenshots/` and `LICENSE` only) and attaches the signed zip and its checksum to a GitHub release. A third job uploads that signed zip to the plugin marketplace.

The signing tool is checked out from the public Hostpanel repository at the commit held in the repository variable `HOSTPANEL_SIGNER_REF`, so the format a package is signed in is the code the host verifies it with.

One-time repository setup, by name only:

* An environment named `release`, restricted to the `v*` tags, with a required reviewer.
* The environment secrets `PLUGIN_SIGNING_KEY` and `PLUGIN_SIGNING_KEY_ID`, and the repository variable `HOSTPANEL_SIGNER_REF`.
* The environment secret `HOSTPANEL_PLUGINS_API_KEY` and the variable `HOSTPANEL_PLUGINS_API_URL`, an `innovayse.com` https origin. The plugin id `namecheap` must be reserved under the official publisher first.

## Brand assets

The Namecheap name and logo belong to Namecheap, Inc. and are used here only to identify the service this plugin connects to; they are not licensed under this repository's license. `assets/icon.svg` is the logo file that namecheap.com itself serves for its own pages (`https://static.nc-img.com/namecheap.svg`), unaltered: only `role="img"` and the title `Namecheap` were added. The cover and the screenshots in `screenshots/` and `design/` embed that same file without changing its shapes or colours. Namecheap publishes no separate brand asset page that the author could find; the logo should be replaced by the file from Namecheap's brand assets if they publish one.

## Licence

`AGPL-3.0`, the GNU Affero General Public License version 3, the same identifier as the `license` member of `plugin.json` and as the other Hostpanel plugins; the code continues Hostpanel's. See [LICENSE](LICENSE) and [NOTICE](NOTICE).
