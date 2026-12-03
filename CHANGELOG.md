# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.3.0]

### Added

- Restore of an expired domain (`IRegistrarRestorePlugin`, capability `registrarRestore`): `namecheap.domains.reactivate`, answered as already applied for a domain the account lists as active.
- Account balance (`IRegistrarBalancePlugin`, capability `registrarBalance`): `namecheap.users.getBalances`.
- Child nameservers (`IRegistrarChildNameserversPlugin`, capability `registrarChildNameservers`): `namecheap.domains.ns.create`, `update`, `delete` and `getInfo`, each idempotent. A name outside the domain and a list of other than one address are refused as an invalid nameserver.
- The availability answer carries a reason (`Registered`, `TldNotSupported`, `Premium`, `Other`), and a premium name is available with the registration and renewal prices Namecheap quotes.

### Changed

- Built on `Hostpanel.Sdk` 3.19.0, pinned as `[3.19.0]`. `minHostVersion` is `0.12.0`.
- A premium name is refused as unavailable when ordered, because the SDK has no premium acknowledgement on an order.
- The command shapes shared by the clients (a value, a change, a purchase) moved from `NamecheapApiClient` to `NamecheapCommandRunner`.
- README: the stale host paragraph is gone, the items that are not implemented are listed with their reason, and the new shapes are listed among the assumptions to verify.

## [1.2.2]

### Fixed

- The minimum host version is 0.10.0, the first Hostpanel that ships Hostpanel.Sdk 3.11.0, so the marketplace accepts the package.

## [1.2.1]

### Changed

- The listing icon is now the brand's official square app icon instead of a wide wordmark, so it stays readable at small sizes and on dark backgrounds.

## [1.2.0]

### Added

- The list of the domains of the account (`IRegistrarDomainListPlugin`, capability `registrarDomainList`): `namecheap.domains.getList` without a search term, 100 domains a page, with the number of the next page as the cursor. A cursor that is not a page number is refused. The lookup of one domain reads its pages through the same call.
- Role contacts. The administrative, technical and billing contacts of a registration and of a contact change are written under the `Admin`, `Tech` and `AuxBilling` prefixes, each from its own contact, and the registrant under `Registrant`. A role without a contact uses the registrant. An incomplete contact of any role refuses the order before anything is sent.

### Changed

- Built on `Hostpanel.Sdk` 3.11.0, pinned as `[3.11.0]`. The settings in `plugin.json` now declare their `connectionRole`: `api_username` is the account name, `api_key` the API key, `client_ip` the calling address, `api_url` the API address and `test_mode` the test mode, so the host builds the connection from the saved settings by role. A test pins the roles. `minHostVersion` is `0.8.0`.
- A registration, a transfer or a contact change that carries registry attributes (`ExtendedAttributes`) is refused and nothing is sent, because the plugin has no table of the parameters Namecheap takes for them. The order is never placed without the attributes the registry asked for.
- A contact change whose other roles differ from the registrant is always sent, because only the registrant can be read back from Namecheap.
- The incoming transfer sends no contact, because Namecheap's transfer command takes none, so the role contacts of a transfer are not used.

## [1.1.0]

### Changed

- `NamecheapApiClient` is split along the existing readers: `NamecheapForms` spells the parameters of each command, `NamecheapRequestSender` adds the credentials and sends the request, `NamecheapAnswers` decides what an answer means (a refusal, a confirmed change, the last page of a list), and the paging numbers and the result element names are named in `NamecheapPaging` and `NamecheapResults`. The client keeps one method per operation. Nothing a caller sees changes.
- Built on `Hostpanel.Sdk` 3.10.0, pinned as `[3.10.0]`. The plugin uses no member added after 3.7.0, so `minHostVersion` is unchanged. The README paragraph about the host version now names what was checked: host 0.7.2 does not load registrar plugins yet, so the paragraph stays and `minHostVersion` is not raised.
- A renewal without the expiry the host held stays a renewal at once, now as a written decision: the host must send `CurrentExpiresAt`, and a repeat of a call without it after a lost answer charges again. The README states it and a test pins it.

### Added

- Tests for the readers of the host records, the contact, the domains and the price list, for the parameters of each command and for the meaning of an answer.
- Tests that a domain stored with Namecheap's domain number, or with a blank reference, keeps renewing and keeps its stored reference, so domains the host registered before the switch carry over.

## [1.0.1]

### Changed

- Built on `Hostpanel.Sdk` 3.7.0, pinned as `[3.7.0]`.
- The mask printed in place of a secret is `SecretMask.Text` of the SDK, not a private copy in `NamecheapConnection`.
- The call to Namecheap uses `PluginHttp` of the SDK for the send, the bounded read of the body and the final host
  check, which the client lacked, instead of a hand written read. The send and the read each have a deadline of 60
  seconds. A refused or dropped connection or a missed deadline arrives as a `PluginHttpException`, which the
  connection test reports as unreachable. An answer that is too large or from another address is a
  `NamecheapUnexpectedReplyException`, mapped in one place.
- An answer whose announced length is above the size limit is refused before any of it is read. An answer that
  announces no length, or a false one, is still refused as soon as it is seen to be larger.
- The tests run `PluginHttpContract.AssertRedirectIsNotFollowedAsync` on the transport.

## [1.0.0]

First release as a separate plugin, moved out of the Hostpanel host.

### Added

- Namecheap registrar through `IRegistrarOperationsPlugin`, `IRegistrarEmailForwardingPlugin`, `IRegistrarDnsManagementPlugin` and `IRegistrarWhoisPlugin` of `Hostpanel.Sdk` 3.6.0: availability, registration, transfer in, renewal, order check, lock, outgoing transfer, privacy, contact, nameservers, DNS records, DNS management, email forwarding, WHOIS, the price list and the connection test.
- Every request goes out through the host's `IPanelTransport`. A repeat after a lost answer is a success: the account is asked what it holds before a purchase, and a renewal compares the expiry with the one the host held.
- Settings `api_username`, `api_key`, `client_ip`, `api_url` and `test_mode`, the keys the built in provider stored, with English, Russian and Armenian texts.
- Tests against a fake Namecheap account at the HTTP boundary, including the SDK's `RegistrarContract` checks, and an architecture test for the layers.
- Marketplace listing: tags, the official logo as the icon, a cover and three screenshots at 1600 by 1000 in `screenshots/`, with their sources in `design/`.
- A signed release workflow with the key held in a protected environment.

### Changed from the built in provider

- Settings: the host wide `Namecheap` section is gone. `Sandbox` is `test_mode` and selects the sandbox address; the live API is never called in test mode. A saved address must be https.
- An account without a user, a key or a calling address refuses every operation as access denied, the availability check included, and sends nothing. `client_ip` is required in the manifest and in the code alike.
- A refusal is a `RegistrarRefusalReason`. Error numbers follow Namecheap's published list: `2019166` is "domain not found" on every command, and is no longer read as too little balance for a purchase; `2030280` is "TLD not supported", not "domain unavailable" (that is `3019166` and `4019166`); `2011170` is no longer an invalid authorization code. Authentication numbers are listed one by one.
- An error number that is not a listed refusal, such as Namecheap's "unknown exceptions" (`5050900`, `5050169`, `5019169`) and the errors of its upstream registry (`3050900`, `3031510`), is an unknown outcome: the call throws and the host retries, where the built in provider answered a refusal that could make the host refund a purchase that had gone through.
- The log carries the command and the error number, never Namecheap's sentence. The transport does not retry reads as the built in client did.
- Register sends `DomainName`, keeps the domain name as the reference, reads the expiry from the account and not as now plus the years, reports a premium name as not available, and refuses a period outside 1 to 10 years.
- Transfer sends `Years=1` and `WGenable`, base64 encodes a code with special characters, finds a held domain or a transfer in progress first (asked for in the in-progress transfer list, since the status text of a transfer is free text), and is answered as still being worked on.
- Renew reads the expiry first and is not repeated for a domain that is already renewed.
- Auto renewal and the authorization code were sent as commands that are not in Namecheap's API; they are not supported. Cancelling a transfer is not supported, as before.
- Privacy switched on forwards to the registrant's address, which Namecheap requires. A contact that has not changed is not sent again, and an incomplete one is refused.
- DNS records: the built in provider dropped the record types the SDK has no value for and wrote the zone back without them, removed a record by its position in the list, and gave a record with no time to live the default of 1800 seconds. The plugin keeps every record, including types the SDK has no value for, finds a record by id or by type, host and value, and refuses SRV, a time to live outside 60 to 60000 and an MX record without a priority. It reads the mail mode of the zone and writes it back (`MX` when it adds an MX record), because Namecheap drops an MX record without an error in any other mode. It refuses a domain that is not on Namecheap's nameservers.
- E-mail forwarding is read and written in the element `DomainEmailForwardingResult` with the destination in the `ForwardTo` attribute, as the open source Namecheap client reads it; the README lists this among the shapes to verify in the sandbox.
- DNS management cannot be switched off (not supported while the domain uses Namecheap's nameservers). Email forwarding switched on is refused for a domain on other nameservers. A forwarding source given as an address is reduced to its mailbox.
- WHOIS reads the dates and the registrant from the account; a name the account does not hold is not found. The built in provider answered made up values.
- The price list is read (exact decimals, years only, the `domains` product type with the `register`, `renew` and `transfer` categories); the built in provider answered an empty list. Namecheap quotes the price of one year and its fee under every duration, so the price of a period is the years times that price plus the fee. The connection test is new.
- Answers are read with `DtdProcessing.Prohibit` and a size limit, and dates with the invariant culture as UTC. The date of a renewal may carry a narrow no-break space before AM or PM, and is read all the same. An answer larger than 32 MiB is not read.
- The package carries `NOTICE` beside `LICENSE`, and the manifest names the licence `AGPL-3.0-or-later`, as the host does.
