# Testing

Tests come with the code, in the same change.

## One test project

`tests/Innovayse.Hostpanel.Plugins.Namecheap.Tests` uses xUnit and FluentAssertions. Its folders mirror the source layers:

| Folder | What it covers |
|---|---|
| `Domain/` | error numbers, names, DNS records, forwarding rules and secret printing, as pure functions |
| `Application/` | the operations, the connection test and the SDK contract checks, against the real Infrastructure code and a fake Namecheap account |
| `Infrastructure/` | the reader of the answers and the wire spelling of Namecheap's API |
| `Architecture/` | the layer rule, below |
| `Fixtures/` | the fake Namecheap account, the transport, the harness, the capturing logger and the invented samples, documented like any other code |

`PluginManifestTests`, `PluginListingTests`, `ReleaseMetadataTests` and `OwnershipTests` stay at the root of the test project.

## No network, no host, no mocks of our own code

- Namecheap is replaced by a fake account, an in-process HTTP handler behind the SDK's `IPanelTransport`. A test never calls the real API and never needs real credentials.
- Do not mock our own types. Use the real plugin and the real client with a fake for the outside edge (the HTTP transport).
- Fixtures contain invented servers, users and keys that cannot work anywhere.

## Tests every change keeps green

- The manifest tests: `plugin.json` parses, its version equals the project version, its entry point implements `IRegistrarOperationsPlugin` in the plugin assembly, its capabilities agree with the interfaces the class implements, its setting keys are the ones the host maps onto the account.
- The behaviour tests: every operation against an account that accepts, refuses, does not hold the domain and cannot be read, and that a secret or Namecheap's sentence never appears in a result, a log line or an exception message.
- The contract tests: `RegistrarContract` from the SDK against a fake account that keeps its state as a real one does, so a repeat of a purchase would buy again unless the plugin recognises the earlier work.
- The architecture test (`Architecture/LayerDependencyTests`): Domain references neither Application nor Infrastructure; Application references no Infrastructure type except in the entry point, which composes the client; every type lives in a layer.

## Running

Needs the .NET 8 SDK only.

```bash
dotnet test
```

CI runs the same command with warnings as errors.
