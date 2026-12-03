# Hostpanel Namecheap plugin

[Hostpanel](https://github.com/innovayse/hostpanel) |
[Documentation](https://hostpanel.innovayse.com/docs/)

Owned and published by Innovayse. The [Namecheap](https://www.namecheap.com) domain registrar for [Hostpanel](https://github.com/innovayse/hostpanel), as an installable registrar plugin. It is the Namecheap provider that was built into the host, moved into its own package. It is built only against the published [`Hostpanel.Sdk`](https://www.nuget.org/packages/Hostpanel.Sdk) package (pinned to 3.19.0) and does not reference the host.

## What it does

The plugin implements `IRegistrarOperationsPlugin` and the optional interfaces `IRegistrarEmailForwardingPlugin`, `IRegistrarDnsManagementPlugin`, `IRegistrarWhoisPlugin`, `IRegistrarDomainListPlugin`, `IRegistrarChildNameserversPlugin`, `IRegistrarRestorePlugin` and `IRegistrarBalancePlugin`. It lists the capabilities `registrarOperations`, `registrarEmailForwarding`, `registrarDnsManagement`, `registrarWhois`, `registrarDomainList`, `registrarChildNameservers`, `registrarRestore` and `registrarBalance`. One plugin serves one Namecheap account: the host hands each call the account it saved, and every request goes out through the host's `IPanelTransport`, so the host's address guard, timeouts and no retry rule apply.

| Operation | How |
|---|---|
| Availability | `namecheap.domains.check`. A name that is taken answers the reason `Registered`, one whose top level domain the API does not offer `TldNotSupported`. A premium name is available with the reason `Premium` and the registration and renewal prices Namecheap quotes (in US dollars); a premium name without a quoted price is not available. |
| Register | Asks the account's list first: a name the account already holds is answered as already applied and is not bought again. Then `namecheap.domains.create`. A purchase counts only when Namecheap confirms it with `Registered="true"`. A refusal as "unavailable" is checked against the account once more, because an order whose answer was lost makes its own retry look unavailable. The expiry is read from the account's list. |
| Transfer in | Looks for the domain and for a transfer already in progress first (the transfer list is asked for the in-progress type, because the description of a transfer is free text), then `namecheap.domains.transfer.create` for one year. The command takes no contact, so the contacts of the order are not sent. A code with special characters is sent base64 encoded, as Namecheap asks. The order is answered as still being worked on, so the host polls. |
| Renew | Reads the expiry first. A domain whose expiry is already at or past the held expiry plus the years is answered as already applied and is not renewed again. Then `namecheap.domains.renew`. Only a host that sends the expiry it held gets this protection: see "Renewal without the held expiry" below. |
| Check an order | A held domain is active. A transfer in the in-progress list keeps the host polling, and one in the cancelled list is refused. |
| Restore | `namecheap.domains.reactivate` for a domain in its grace or redemption period (`IsExpired` in the account list). A domain the list shows as active is answered as already applied and is not charged again. |
| Balance | `namecheap.users.getBalances`: the available balance and its currency, so the host can check funds before an order. |
| Child nameservers | `namecheap.domains.ns.create`, `update` and `delete`, after `ns.getInfo`, so a repeat is answered as already applied. The name must be under the domain, and Namecheap keeps one address per nameserver, so a list of any other length is refused as an invalid nameserver. |
| Registrar lock, outgoing transfer | `namecheap.domains.setRegistrarLock`, after reading the state. Preparing an outgoing transfer unlocks the domain. |
| Privacy | Reads the subscription of the domain, then switches it with `namecheap.whoisguard.enable` or `disable`. Switching on forwards privacy mail to the registrant's address, which Namecheap requires. |
| Contact | Reads and replaces the registrant contact. Namecheap takes four roles (`Registrant`, `Tech`, `Admin` and `AuxBilling`, the billing contact), and each is written from its own contact: the administrative, technical and billing contacts the host sends in `RoleContacts`, and the registrant for any role the host sent none for. Every role must be complete, or the change is refused as an invalid contact before anything is sent. Only the registrant can be read back, so an unchanged registrant is not sent again only when no other role differs from it. |
| Domain list | `namecheap.domains.getList` without a search term, 100 domains a page. The cursor the host sends back is the number of the next page, and the last page has none. A cursor that is not a page number is refused. |
| Registry attributes | The plugin has no table that maps the attributes a registry requires for a top level domain (a nexus category, a company number) to the parameters Namecheap takes, so it cannot send them. An order, a transfer or a contact change that carries `ExtendedAttributes` is refused (`Other`) and nothing is sent, never ordered without them. The agreement of the end user (`Agreement`) has no field in Namecheap's API and is not sent. |
| Nameservers | `namecheap.domains.dns.setCustom`, after comparing with the current list. |
| DNS records | `getHosts` and `setHosts`. Namecheap replaces the whole zone on a write, so a change reads the zone, edits the list in memory and writes it back, keeping every record it did not touch, including types the SDK has no value for (CAA, URL redirects). Namecheap drops a mail exchanger record without an error unless the mail mode of the zone is `MX`, so the zone is read with its `EmailType`, a write that adds an MX record sends `EmailType=MX`, and any other write sends back the mode it read. Nothing is written when the zone cannot be read or the domain is not on Namecheap's nameservers. |
| DNS management | Switching on delegates the domain to Namecheap's nameservers (`setDefault`). Namecheap has no call that switches it off, so that is answered as not supported. |
| Email forwarding | `getEmailForwarding` and `setEmailForwarding`, with the same read, edit and write back. Both answer in the element `DomainEmailForwardingResult`, and a rule is a `Forward` element whose `mailbox` and `ForwardTo` attributes hold the local part and the destination (see the assumptions to verify below). Forwarding has no switch: it is on when rules exist and works only for a domain on Namecheap's own nameservers, which the account list tells before anything is read or written. |
| WHOIS | The record of a domain the account holds, from `getInfo` and `getContacts`. Namecheap's API has no lookup for other names, so those are answered as not found. |
| Price list | `namecheap.users.getPricing`. The `domains` product type with the `register`, `renew` and `transfer` categories is read. Namecheap quotes the price of one year, with the fee that goes with it (`AdditionalCost`, for example the ICANN fee), under every duration, while the SDK asks for the price of the period, so a period costs the years times the price of a year plus its fee. Amounts are read exactly as written, with the invariant culture and no rounding, for periods in years. A price or a fee that cannot be read stops the list. |
| Test connection | `namecheap.domains.getList` for one page. The domain count is the account count. Connected, authentication failed (a listed authentication error number), not configured (no user, key or calling address saved) or unreachable. |
| Auto renewal, authorization code, cancel transfer | Not supported: Namecheap's published API has no such command. |

A refusal, a domain the account does not hold and an operation Namecheap does not have are outcomes. The plugin throws only when it does not know what happened: the request failed, the answer was not Namecheap's XML, the error number is not one of the listed refusals (the "unknown exceptions" and the errors of Namecheap's upstream registry say nothing about whether a purchase went through), a purchase was not confirmed, or a zone could not be read as written. An answer larger than 32 MiB is not read; it is an unexpected reply, like an answer that is not Namecheap's XML. Namecheap's own sentence, the API key, the authorization code and the contact never appear in a result, a log line or an exception message. The log carries command names and error numbers.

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
| `client_ip` | text | yes | The IPv4 address of the server as it is allow-listed for the API in the Namecheap account. Namecheap asks for it with every command, so an account without it is refused like one without a key. |
| `api_url` | url | no | Leave empty for the live API. Only an https address is accepted. |
| `test_mode` | boolean | no | Use the sandbox API. The live API is never called in test mode. |

### Changes from the built in provider

Operators and the host change in these ways when a domain moves from the provider built into the host to this plugin.

Settings and connection:

* **Settings.** The host wide `Namecheap` section (`ApiUser`, `ApiKey`, `ClientIp`, `ApiUrl`, `Sandbox`) is gone. The account is saved as the settings above. `Sandbox` is the `test_mode` setting and now selects the sandbox address; `ApiUrl` is optional and defaults to the live API.
* **Address.** A saved address must be https and carry no user information, query or fragment. In test mode the live address is refused.
* **Not configured.** An account without a user, a key or a calling address refuses every operation as access denied, the availability check included (the built in provider threw for it), and sends nothing. The built in provider treated the calling address as optional; Namecheap requires one, so `client_ip` is required in the manifest and in the code alike.
* **Network.** Requests go through the host's transport. The built in client retried read commands by itself; the transport never repeats a request, so a failed read throws and the host retries.
* **Logs.** The built in provider logged Namecheap's own refusal sentence. The plugin logs the command and the error number only.
* **XML.** Answers are read with `DtdProcessing.Prohibit` and a size limit.

Outcomes and error numbers:

* **Outcomes.** A refusal is a `RegistrarRefusalReason`, not a failed result with a `REGISTRAR_*` code, and a domain the account does not hold is not found.
* **Error numbers follow Namecheap's published list.** `2019166` is "domain not found" on every command, a purchase included; the built in provider read it as too little balance for a purchase, but the list names no insufficient funds number, so that reading is gone and `InsufficientFunds` is never answered by the plugin: the host checks the funds before an order with the balance read. An error number that the plugin does not list as a refusal, such as `5050900`, `5050169`, `5019169`, `3050900` and `3031510` (Namecheap's "unknown exceptions" and the errors of its upstream registry), is an unknown outcome: the call throws and the host retries, where the built in provider answered a refusal that made the host refund a purchase that might have gone through. The authentication numbers are listed one by one instead of being read from a prefix of the number. `2030280` is "TLD not supported in API" and is no longer read as "domain unavailable"; unavailable is `3019166` and `4019166`. `2011170` is a promotion code error and is no longer read as an invalid authorization code, so `EppCodeInvalid` is never answered.

Purchases:

* **Register.** The domain is sent as `DomainName` (the documented parameter) instead of `SLD` and `TLD`. The reference to keep is the domain name, not Namecheap's domain id, because it must stay the same across a retry, and later calls address the domain by name anyway. The expiry is read from the account's list instead of being computed as now plus the years. A premium name is refused as unavailable and nothing is sent to buy it, because the SDK has no way for the host to acknowledge a premium price on an order. A period outside 1 to 10 years is refused before anything is sent. The auto renewal option is ignored.
* **Transfer.** `Years=1` and `WGenable` are sent (the built in provider omitted them). A transfer in progress or a held domain is found first. An accepted transfer is answered as still being worked on.
* **Renew.** The expiry is read first and a repeat is answered as already applied. A domain Namecheap does not hold is not found.

Domains the host already holds:

* **Settings.** A saved account is read under the keys the built in provider stored: `api_username`, `api_key` and `client_ip`. Nothing has to be entered again.
* **Stored references.** The built in provider stored Namecheap's domain number (or the name) as the reference of a domain. The plugin addresses every command by the domain name, never by the reference, so such a domain keeps renewing. The stored reference is handed back unchanged by a renewal and an order check, and a blank one is answered with the name. Tests pin this.

Settings of a domain:

* **Auto renewal and authorization code.** The built in provider sent `namecheap.domains.setAutoRenew` and `namecheap.domains.getEPPCode`, which are not in Namecheap's published API. Both are answered as not supported, and so is cancelling a transfer, as before.
* **Privacy.** Switching on sends the registrant's address as the forwarding address; the built in provider sent an empty one, which Namecheap refuses. A domain without a subscription cannot be switched on (reason `Other`) and is already off.
* **Contact.** An unchanged contact is not sent again, and an incomplete contact is refused as `ContactInvalid` before anything is sent.
* **Nameservers, lock.** The state is read first, so a repeat is answered as already applied. A list that is empty or has a blank entry is refused.

DNS, forwarding and WHOIS:

* **DNS records.** The built in provider read the host records (Namecheap sends them as `host` elements, which it read correctly) but dropped the types the SDK has no value for and wrote the zone back without them, removed a record by its position in the list, and gave a record with no time to live the default of 1800 seconds. The plugin keeps records of every type, writes the mail mode (`MX` when it adds an MX record, otherwise the mode it read), and refuses a domain that is not on Namecheap's nameservers. A record is found by its id or by type, host and value, not by position. SRV records, a time to live outside 60 to 60000 and an MX record without a priority are refused. A record with no readable time to live throws instead of being written back with a default.
* **DNS management.** Switching off was a success without a call; it is now not supported when the domain is on Namecheap's nameservers and already applied when it is not.
* **Email forwarding.** Switching on was a success without a call; it is now already applied for a domain on Namecheap's nameservers and refused for any other. A source given as a whole address is reduced to its mailbox. Adding a rule for a mailbox that has one replaces it, as before.
* **WHOIS.** The built in provider read attributes Namecheap does not send, so it answered "Namecheap", an empty registrant and the earliest and latest possible dates. The plugin reads the dates and the registrant from `getInfo` and `getContacts`, answers not found for a name the account does not hold, and throws when the dates are missing.

Additions:

* **Price list.** The built in provider answered an empty list. The plugin reads the price list, with the price of a period as the years times the price of a year plus its fee.
* **Connection test.** New: it was not part of the built in provider.
* **Order check.** The built in provider assumed an expiry of a year from now when Namecheap gave none; the plugin answers none.

### Renewal without the held expiry

The SDK lets the host renew without the expiry it held before the first call (`CurrentExpiresAt` is empty). A renewal charges the account every time, and the only way the plugin can tell a repeat from a first call is to compare the expiry Namecheap reports with the held one plus the years. Without the held expiry there is nothing to compare: the domain is renewed at once, and a repeat of that call after an answer that was lost renews and charges again. A host that renews through this plugin should always send the expiry it held.

**Decision.** The plugin does not refuse such a renewal. Refusing it would stop every renewal from a host that does not send the expiry, and a renewal the customer has paid for must not fail for a reason on the host side. The requirement is therefore the host's: send `CurrentExpiresAt` with every renewal. A test pins the behaviour (`Renew_WithoutTheHeldExpiry_RenewsOnEveryCall`). When the host holds an expiry and Namecheap lists the domain without one, the call throws and nothing is bought, as before.

### Calls the host's transport must not redirect

The API key is sent in the body of the request, never in the address. A redirect would send that body, key included, to the address it points to, so the host's transport for plugins must not follow redirects. The plugin cannot enforce this itself: it never builds a handler and only uses the client the transport gives it.

### Moving from the built in provider

This plugin does not remove the built in provider from the host. The host drops its provider in a separate change, and the list of everything that change must delete is in [docs/host-removal.md](docs/host-removal.md).

### Not implemented, and why

* **SSL certificates (`namecheap.ssl.*`).** A certificate is sold by a plugin of the certificate type, not by a registrar plugin, so it belongs in its own repository (`hostpanel-namecheap-ssl`), not in this one.
* **Privacy lifecycle (`whoisguard.renew`, `allot`, `getList`, `changeemailaddress`).** The SDK has no interface for a registrar plugin to sell or renew a privacy product; the privacy switch keeps answering `Other` for a domain without a subscription.
* **Transfer status and resubmit (`domains.transfer.getStatus`, `updateStatus`).** The SDK has no interface to read a stuck transfer or resubmit it; the order check keeps polling through the transfer list.
* **`domains.getTldList`.** Nothing in the SDK consumes the list. A name under an unsupported top level domain already answers `TldNotSupported` from the check and from an order.
* **Pre purchase balance check.** The host reads the balance (`IRegistrarBalancePlugin`) before an order. The plugin does not map an error number to `InsufficientFunds`, because no number for it is confirmed.
* **Shared domain name type.** SDK 3.19.0 has no shared domain name parser (`RegistrarDomain` carries the name and the reference only), so `NamecheapDomainName` stays.

### Assumptions to verify in the sandbox

The plugin was written against the response shapes of Namecheap's published API and the captured examples of an open source client, not against a live account. These shapes are the ones to confirm in the sandbox (`test_mode`) before a release:

* **E-mail forwarding.** The answer to both `getEmailForwarding` and `setEmailForwarding` is read from the element `DomainEmailForwardingResult`, and the destination of a rule from the `ForwardTo` attribute of its `Forward` element, as the open source client reads them. The published response table only says "Mailbox", so this is the least certain shape. A wrong name makes every forwarding write throw instead of changing anything.
* **Confirmation of a transfer.** An incoming transfer counts only when the answer carries `Transfer="true"`, as the built in provider read it. The captured example of the open source client has no such attribute; if the sandbox answers without it, the check has to confirm by `TransferID` instead.
* **Price of a period.** Namecheap quotes the same price under every duration of a product (`PricingType="MULTIPLE"` in the capture), so the plugin multiplies the price of a year and its fee by the years. If a product is ever quoted as a total, its periods would be overstated.
* **Authentication numbers.** `1010101`, `1011102`, `1017150` and `1019103` are read as "access denied", from the built in provider. Provoke each one in the sandbox (a wrong key, a locked user, an address that is not allow-listed) and confirm the number before relying on the connection test saying "authentication failed"; an unlisted number shows as unreachable.
* **Error numbers.** `2030280`, `2011280`, `3019166`, `4019166`, `3019510`, the contact numbers (`2015182`, `2011322` and `201032x`), `2011168`, `3011288`, `3013288` and the authentication numbers carry over from the built in provider and are not in the open source client's copy of the documentation; `2019166`, `2016166`, `3016166` and `2033409` are. `2030166` and `4011103` are documented with different meanings on different commands, so the plugin does not map them: they stay unknown outcomes and the call throws.
* **Mail mode.** Writing `EmailType=MX` to add an MX record to a zone on a mail service (`FWD`, `OX`, `GMAIL`) switches that service off, as an open source client observed in the sandbox only.
* **Restore, balance and child nameservers.** The elements and attributes of `domains.reactivate` (`DomainReactivateResult`, `IsSuccess`), `users.getBalances` (`UserGetBalancesResult`, `Currency`, `AvailableBalance`) and `domains.ns.create`, `update`, `delete` and `getInfo` (`DomainNSCreateResult` and its siblings, `IsSuccess`, and the `IP` of `DomainNSInfoResult`) are written from Namecheap's published pages and are not confirmed against a sandbox. A child nameserver that does not exist is read from the not found error numbers listed above; any other number is an unknown outcome and the call throws. The premium prices of a check answer (`PremiumRegistrationPrice`, `PremiumRenewalPrice`) and their currency (US dollars) are assumed in the same way.
* **Domain list.** `getList` without a `SearchTerm` is read as returning every domain of the account, in pages of 100 (the most Namecheap allows), so the domain list is read page by page. A search term applied by default, or a smaller page size, would make the list miss domains.
* **Contacts read back.** Only the registrant is read back from `getContacts`, which may answer all four roles; this is unverified. A contact change is therefore compared on the registrant alone, and a set whose other roles differ from the registrant is always sent.

## Host version

`minHostVersion` in `plugin.json` is `0.10.0`, the first host that ships SDK 3.19.0. The plugin reads members added up to SDK 3.19.0 (`RoleContacts`, `ExtendedAttributes`, `IRegistrarDomainListPlugin`, the availability reason and premium price, `IRegistrarChildNameserversPlugin`, `IRegistrarRestorePlugin` and `IRegistrarBalancePlugin`), and the host builds the connection from the `connectionRole` its settings declare, so the host has to be one that knows them..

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
assets/icon.png                                    the plugin icon named by "icon" in plugin.json (the brand's official square app icon, PNG)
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
3. `release.yml` builds and tests without any secret, then a second job in the protected `release` environment signs the staged folder (the plugin assembly, `plugin.json`, `CHANGELOG.md`, `assets/icon.png`, `screenshots/`, `LICENSE` and `NOTICE` only) and attaches the signed zip and its checksum to a GitHub release. A third job uploads that signed zip to the plugin marketplace.

The signing tool is checked out from the public Hostpanel repository at the commit held in the repository variable `HOSTPANEL_SIGNER_REF`, so the format a package is signed in is the code the host verifies it with.

One-time repository setup, by name only:

* An environment named `release`, restricted to the `v*` tags, with a required reviewer.
* The environment secrets `PLUGIN_SIGNING_KEY` and `PLUGIN_SIGNING_KEY_ID`, and the repository variable `HOSTPANEL_SIGNER_REF`.
* The environment secret `HOSTPANEL_PLUGINS_API_KEY` and the variable `HOSTPANEL_PLUGINS_API_URL`, an `innovayse.com` https origin. The plugin id `namecheap` must be reserved under the official publisher first.

## Brand assets

The Namecheap name and logo belong to Namecheap, Inc. and are used here only to identify the service this plugin connects to; they are not licensed under this repository's license. `assets/icon.png` is Namecheap's official square app icon as the site of Namecheap publishes it, cropped by one pixel column from 153 by 152 to 152 by 152 pixels so that it is square; nothing else was changed. The cover and the screenshots in `screenshots/` and `design/` embed the logo file that namecheap.com itself serves for its own pages (`https://static.nc-img.com/namecheap.svg`) without changing its shapes or colours.

## Licence

`AGPL-3.0-or-later`, the GNU Affero General Public License version 3 or any later version, the same identifier as the `license` member of `plugin.json`; Hostpanel is licensed the same way and the code continues Hostpanel's. See [LICENSE](LICENSE) and [NOTICE](NOTICE).
