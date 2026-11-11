# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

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
- An account without a user or a key refuses every operation as access denied, the availability check included, and sends nothing.
- A refusal is a `RegistrarRefusalReason`. Error numbers follow Namecheap's published list: `2019166` is "domain not found", and is read as too little balance only for a purchase; `2030280` is "TLD not supported", not "domain unavailable" (that is `3019166` and `4019166`); `2011170` is no longer an invalid authorization code.
- The log carries the command and the error number, never Namecheap's sentence. The transport does not retry reads as the built in client did.
- Register sends `DomainName`, keeps the domain name as the reference, reads the expiry from the account and not as now plus the years, reports a premium name as not available, and refuses a period outside 1 to 10 years.
- Transfer sends `Years=1` and `WGenable`, base64 encodes a code with special characters, finds a held domain or a transfer in progress first, and is answered as still being worked on.
- Renew reads the expiry first and is not repeated for a domain that is already renewed.
- Auto renewal and the authorization code were sent as commands that are not in Namecheap's API; they are not supported. Cancelling a transfer is not supported, as before.
- Privacy switched on forwards to the registrant's address, which Namecheap requires. A contact that has not changed is not sent again, and an incomplete one is refused.
- DNS records: the built in provider read an empty zone because it looked for `host` instead of `Host`, so every change wrote a zone holding one record. The plugin keeps every record, including types the SDK has no value for, finds a record by id or by type, host and value, and refuses SRV, a time to live outside 60 to 60000 and an MX record without a priority.
- DNS management cannot be switched off (not supported while the domain uses Namecheap's nameservers). Email forwarding switched on is refused for a domain on other nameservers. A forwarding source given as an address is reduced to its mailbox.
- WHOIS reads the dates and the registrant from the account; a name the account does not hold is not found. The built in provider answered made up values.
- The price list is read (exact decimals, years only); the built in provider answered an empty list. The connection test is new.
- Answers are read with `DtdProcessing.Prohibit` and a size limit, and dates with the invariant culture as UTC.
