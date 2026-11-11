# What the host deletes when it drops its Namecheap provider

This is the list for the change in the Hostpanel repository that removes the built in Namecheap provider after this plugin is released. Paths are relative to the root of that repository. Nothing specific to the provider may stay.

## Delete whole files

* `backend/src/Innovayse.Hostpanel.Infrastructure/Integrations/Namecheap/` with all of its files:
  `NamecheapRegistrarProvider.cs`, `NamecheapClient.cs`, `NamecheapCommand.cs`, `NamecheapEmailForward.cs`, `NamecheapPurchaseOutcome.cs`, `RegistrarException.cs`, `DomainNotAvailableException.cs`, `InsufficientFundsException.cs`, `InvalidEppCodeException.cs`, `Settings/NamecheapOptions.cs`.
* `backend/tests/Innovayse.Hostpanel.Integration.Tests/Adapters/Integrations/Namecheap/NamecheapRegistrarProviderTests.cs`.
* `admin/public/integrations/namecheap.svg` (and the built copy `admin/dist/integrations/namecheap.svg`, which the build regenerates).

## Edit

Backend, wiring and shared code:

* `backend/src/Innovayse.Hostpanel.Infrastructure/DependencyInjection.cs`: the two `using` lines for `Integrations.Namecheap` and `Integrations.Namecheap.Settings`; `services.AddScoped<NamecheapRegistrarProvider>();`; the comment and the block that starts with `services.AddHttpClient<NamecheapClient>` and ends with the `NamecheapOptions` `ValidateOnStart()` (about lines 773 to 789).
* `backend/src/Innovayse.Hostpanel.Infrastructure/Registrar/RegistrarProviderFactory.cs`: the `using`, the `_namecheap` field, the constructor parameter and its assignment, and the `RegistrarModule.Namecheap => _namecheap` arm.
* `backend/src/Innovayse.Hostpanel.Infrastructure/Integrations/RegistrarFailure.cs`: remove `RegistrarException or` and the `using` of the Namecheap namespace. The class stays: the other registrar providers use it.
* `backend/src/Innovayse.Hostpanel.Infrastructure/Resilience/Settings/HttpResilienceOptions.cs`: the `Namecheap` profile property (about lines 305 to 330) and the `yield return new NamedResilienceProfile(nameof(Namecheap), Namecheap);` line (about line 426).
* `backend/src/Innovayse.Hostpanel.Infrastructure/Resilience/Extensions/HttpClientResilienceExtensions.cs`: the constants `NamecheapReadPrefix`, `NamecheapCheckCommand` and `NamecheapCommandParameter`, `AddNamecheapResilience`, `IsNamecheapRepeatable`, the reader of the `Command` query parameter, and the Namecheap wording in the class comments (about lines 33 to 55, 208 to 213, 257 to 315).
* `backend/src/Innovayse.Hostpanel.Infrastructure/Resilience/HttpBackstopTimeouts.cs`: "and Namecheap" in the comment of the registrar timeout.
* The options file of the other registrar provider, under `backend/src/Innovayse.Hostpanel.Infrastructure/Integrations/`: the comparison with Namecheap in the class comment.
* `backend/src/Innovayse.Hostpanel.Domain/Settings/IntegrationSlugs.cs`: the `Namecheap = "namecheap"` constant.
* `backend/src/Innovayse.Hostpanel.Application/Admin/Integrations/Common/IntegrationCatalogue.cs`: the `[IntegrationSlugs.Namecheap]` entry (its three fields `api_key`, `api_username`, `client_ip` and the secret list). The plugin declares the same keys in its manifest.
* `backend/src/Innovayse.Hostpanel.Domain/Domains/Enums/RegistrarModule.cs`: the `Namecheap = 1` value. This value is stored in the database (a persisted enum), so deleting it needs a data decision first: rows that hold `1` must be mapped to the way the host names a plugin registrar, in a `dotnet ef` migration made by the owner, never a hand written one. Until then the value cannot simply go.
* `backend/src/Innovayse.Hostpanel.Infrastructure/Persistence/DevDataSeeder.cs`: the `"Namecheap"` registrar column of the sample domains (about lines 815 to 821) and the `domain.registrar_default` setting whose value is `"Namecheap"` (about line 935).

Backend tests:

* `backend/tests/Innovayse.Hostpanel.Domain.Tests/Domains/RegisteredDomainTests.cs`: the three `RegistrarModule.Namecheap` uses (about lines 93 to 99); use another registrar module.
* `backend/tests/Innovayse.Hostpanel.Domain.Tests/Settings/SecretSettingKeysTests.cs`: the `[InlineData("integration:namecheap:api_key")]` line.
* `backend/tests/Innovayse.Hostpanel.Integration.Tests/Admin/Integrations/SaveIntegrationConfigTests.cs`: the `namecheap` slug and the `integration:namecheap:*` keys (about lines 25 to 90); use another registrar slug from the catalogue.
* `backend/tests/Innovayse.Hostpanel.Integration.Tests/Domains/RegistrarRoutingTests.cs`: the `_namecheap` recording registrar and its `RegistrarModule.Namecheap` routing (about lines 25 to 186); the routing tests need another second module.
* `backend/tests/Innovayse.Hostpanel.Architecture.Tests/NoVendorNamesTests.cs`: the `Namecheap` word in the vendor name pattern may stay as a guard that the name does not return to the SDK; remove it only if the guard should not cover it.

Admin frontend:

* `admin/src/types/registrarmodule.ts`: `Namecheap = 'Namecheap'`.
* `admin/src/types/integration.ts`: `Namecheap: 'namecheap'`.
* `admin/src/types/integrationmeta.ts`: the `namecheap` entry (about lines 54 to 66) and the Namecheap field labels reused at about lines 87, 98 and 136.
* `admin/src/locales/{en,ru,hy}/integrationMeta.json`: the `namecheap` object (`shortDescription`, `fieldApiKey`, `fieldApiUsername`, `fieldClientIp`).
* `admin/src/locales/{en,ru,hy}/settings.json`: `settings.tldConfigs.namecheap` (line 574).
* `admin/src/views/TldConfigFormView.vue` (line 66) and `admin/src/views/TldConfigsView.vue` (lines 95, 102 and 115): the Namecheap options, the badge colour and the import choice.
* `admin/tests/composables/apis/useTldConfigsApi.test.ts`, `admin/tests/stores/tldConfigs.test.ts`, `admin/tests/views/TldConfigFormView.test.ts` and `admin/tests/views/TldConfigsView.test.ts`: the `'Namecheap'` values and the `/import/Namecheap` route; use the other registrar.

Documents:

* `README.md` (lines 85, 103 and 112): the lists of registrars; the Namecheap entry becomes "plugin".
* `rules/project.md` (line 1836): `NamecheapOptions` in the list of option classes.
* `CHANGELOG.md`: a new entry that says the provider moved to the plugin. The older entries that mention Namecheap are history and stay.

Configuration:

* The `Namecheap` configuration section (`Namecheap__ApiUser`, `Namecheap__ApiKey`, `Namecheap__ClientIp`, `Namecheap__ApiUrl`, `Namecheap__Sandbox`) and the `Resilience:Namecheap` profile in any deployment file or environment. None is in the repository's tracked configuration; check the deployments.
* The saved settings `integration:namecheap:api_username`, `integration:namecheap:api_key` and `integration:namecheap:client_ip` stay as they are: the plugin has the same id and keys.
