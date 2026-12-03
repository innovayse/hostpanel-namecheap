using Hostpanel.Sdk.Base;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Registrar;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Application;

/// <summary>
/// The Namecheap domain registrar plugin: the entry point named in <c>plugin.json</c>. It implements the domain
/// operations of <see cref="IRegistrarOperationsPlugin"/> and the optional e-mail forwarding, DNS management, WHOIS and
/// domain list interfaces, and hands each operation to the class that owns it. It is the one place that composes the
/// Infrastructure client, since the host builds the plugin from its configuration and its transport.
/// </summary>
/// <remarks>
/// One plugin serves one Namecheap account, which arrives in every call as a <see cref="RegistrarConnection"/>; the
/// plugin keeps no state between calls. A refusal, a domain the account does not hold and an operation Namecheap does
/// not have are outcomes. The plugin throws only when it does not know what happened. The API key, the authorization
/// code, the contact and Namecheap's own sentences never reach a result, a log line or an exception message.
/// </remarks>
public sealed class NamecheapRegistrarPlugin :
    RegistrarProviderBase,
    IRegistrarOperationsPlugin,
    IRegistrarEmailForwardingPlugin,
    IRegistrarDnsManagementPlugin,
    IRegistrarWhoisPlugin,
    IRegistrarDomainListPlugin,
    IRegistrarChildNameserversPlugin,
    IRegistrarRestorePlugin,
    IRegistrarBalancePlugin
{
    /// <summary>The plugin id as declared in plugin.json.</summary>
    public const string PluginId = "namecheap";

    /// <summary>The operations that sell a domain.</summary>
    private readonly NamecheapOrderOperations _orders;

    /// <summary>The operations that change the settings of a domain.</summary>
    private readonly NamecheapDomainSettingsOperations _settings;

    /// <summary>The DNS operations.</summary>
    private readonly NamecheapDnsOperations _dns;

    /// <summary>The e-mail forwarding operations.</summary>
    private readonly NamecheapEmailForwardingOperations _forwarding;

    /// <summary>The operations about the account.</summary>
    private readonly NamecheapAccountOperations _account;

    /// <summary>The list of the domains the account holds.</summary>
    private readonly NamecheapDomainListOperations _domainList;

    /// <summary>The child nameservers of a domain.</summary>
    private readonly NamecheapChildNameserverOperations _childNameservers;

    /// <summary>Initializes the plugin; the host builds it from its configuration and its transport.</summary>
    /// <param name="configuration">Composed configuration carrying the plugin settings.</param>
    /// <param name="logger">Structured logger, also used by the API client.</param>
    /// <param name="transport">The host's transport, the only way the plugin reaches Namecheap.</param>
    public NamecheapRegistrarPlugin(
        IConfiguration configuration,
        ILogger<NamecheapRegistrarPlugin> logger,
        IPanelTransport transport)
        : base(PluginId, configuration, logger)
    {
        var api = new NamecheapApiClient(transport, logger);
        _orders = new NamecheapOrderOperations(api, logger);
        _settings = new NamecheapDomainSettingsOperations(api);
        _dns = new NamecheapDnsOperations(api);
        _forwarding = new NamecheapEmailForwardingOperations(api);
        _account = new NamecheapAccountOperations(api, logger);
        _domainList = new NamecheapDomainListOperations(api);
        _childNameservers = new NamecheapChildNameserverOperations(api, new NamecheapNameserverClient(transport, logger));
    }

    /// <inheritdoc/>
    public Task<ValueResult<RegistrarAvailability, RegistrarRefusalReason>> CheckAvailabilityAsync(
        RegistrarAvailabilityContext context,
        CancellationToken ct)
    {
        return _orders.CheckAvailabilityAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> RegisterAsync(
        RegistrarRegisterContext context,
        CancellationToken ct)
    {
        return _orders.RegisterAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> TransferAsync(
        RegistrarTransferContext context,
        CancellationToken ct)
    {
        return _orders.TransferAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> RenewAsync(
        RegistrarRenewContext context,
        CancellationToken ct)
    {
        return _orders.RenewAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> CheckDomainActiveAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        return _orders.CheckDomainActiveAsync(context, ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Namecheap's API has no call that cancels a transfer; only its support can, so this is always not supported.
    /// </remarks>
    public Task<OperationResult<RegistrarRefusalReason>> CancelTransferAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        return Task.FromResult(OperationResult<RegistrarRefusalReason>.NotSupported());
    }

    /// <inheritdoc/>
    public Task<OperationResult<RegistrarRefusalReason>> InitiateOutgoingTransferAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        return _settings.InitiateOutgoingTransferAsync(context, ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Namecheap's API never reveals the authorization code of a domain; it is read in the account's web pages.
    /// </remarks>
    public Task<ValueResult<RegistrarEppCode, RegistrarRefusalReason>> GetEppCodeAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        return Task.FromResult(ValueResult<RegistrarEppCode, RegistrarRefusalReason>.NotSupported());
    }

    /// <inheritdoc/>
    public Task<OperationResult<RegistrarRefusalReason>> SetNameserversAsync(
        RegistrarNameserversContext context,
        CancellationToken ct)
    {
        return _settings.SetNameserversAsync(context, ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The domain commands of Namecheap's API have no auto renewal switch, so this is always not supported.
    /// </remarks>
    public Task<OperationResult<RegistrarRefusalReason>> SetAutoRenewAsync(
        RegistrarFlagContext context,
        CancellationToken ct)
    {
        return Task.FromResult(OperationResult<RegistrarRefusalReason>.NotSupported());
    }

    /// <inheritdoc/>
    public Task<OperationResult<RegistrarRefusalReason>> SetWhoisPrivacyAsync(
        RegistrarFlagContext context,
        CancellationToken ct)
    {
        return _settings.SetWhoisPrivacyAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<OperationResult<RegistrarRefusalReason>> SetRegistrarLockAsync(
        RegistrarFlagContext context,
        CancellationToken ct)
    {
        return _settings.SetRegistrarLockAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<RegistrarContact, RegistrarRefusalReason>> GetContactAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        return _settings.GetContactAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<OperationResult<RegistrarRefusalReason>> SetContactAsync(
        RegistrarContactContext context,
        CancellationToken ct)
    {
        return _settings.SetContactAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<IReadOnlyList<RegistrarDnsRecord>, RegistrarRefusalReason>> GetDnsRecordsAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        return _dns.GetDnsRecordsAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<OperationResult<RegistrarRefusalReason>> AddDnsRecordAsync(
        RegistrarDnsRecordContext context,
        CancellationToken ct)
    {
        return _dns.AddDnsRecordAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<OperationResult<RegistrarRefusalReason>> UpdateDnsRecordAsync(
        RegistrarDnsRecordUpdateContext context,
        CancellationToken ct)
    {
        return _dns.UpdateDnsRecordAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<OperationResult<RegistrarRefusalReason>> DeleteDnsRecordAsync(
        RegistrarDnsRecordRemovalContext context,
        CancellationToken ct)
    {
        return _dns.DeleteDnsRecordAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<IReadOnlyList<RegistrarTldPricing>, RegistrarRefusalReason>> GetTldPricingAsync(
        RegistrarPricingContext context,
        CancellationToken ct)
    {
        return _account.GetTldPricingAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<PanelConnectionTestResult> TestConnectionAsync(
        RegistrarTestConnectionContext context,
        CancellationToken ct)
    {
        return _account.TestConnectionAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<OperationResult<RegistrarRefusalReason>> SetEmailForwardingAsync(
        RegistrarFlagContext context,
        CancellationToken ct)
    {
        return _forwarding.SetEmailForwardingAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<OperationResult<RegistrarRefusalReason>> AddEmailForwardingRuleAsync(
        RegistrarEmailForwardingRuleContext context,
        CancellationToken ct)
    {
        return _forwarding.AddEmailForwardingRuleAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<OperationResult<RegistrarRefusalReason>> UpdateEmailForwardingRuleAsync(
        RegistrarEmailForwardingRuleContext context,
        CancellationToken ct)
    {
        return _forwarding.UpdateEmailForwardingRuleAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<OperationResult<RegistrarRefusalReason>> DeleteEmailForwardingRuleAsync(
        RegistrarEmailForwardingRemovalContext context,
        CancellationToken ct)
    {
        return _forwarding.DeleteEmailForwardingRuleAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<OperationResult<RegistrarRefusalReason>> SetDnsManagementAsync(
        RegistrarFlagContext context,
        CancellationToken ct)
    {
        return _dns.SetDnsManagementAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<RegistrarWhois, RegistrarRefusalReason>> GetWhoisAsync(
        RegistrarWhoisContext context,
        CancellationToken ct)
    {
        return _account.GetWhoisAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<RegistrarDomainPage, RegistrarRefusalReason>> ListDomainsAsync(
        RegistrarDomainListContext context,
        CancellationToken ct)
    {
        return _domainList.ListDomainsAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<OperationResult<RegistrarRefusalReason>> CreateChildNameserverAsync(
        RegistrarChildNameserverContext context,
        CancellationToken ct)
    {
        return _childNameservers.CreateAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<OperationResult<RegistrarRefusalReason>> UpdateChildNameserverAsync(
        RegistrarChildNameserverContext context,
        CancellationToken ct)
    {
        return _childNameservers.UpdateAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<OperationResult<RegistrarRefusalReason>> DeleteChildNameserverAsync(
        RegistrarChildNameserverRemovalContext context,
        CancellationToken ct)
    {
        return _childNameservers.DeleteAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> RestoreDomainAsync(
        RegistrarDomainContext context,
        CancellationToken ct)
    {
        return _orders.RestoreDomainAsync(context, ct);
    }

    /// <inheritdoc/>
    public Task<ValueResult<RegistrarBalance, RegistrarRefusalReason>> GetBalanceAsync(
        RegistrarBalanceContext context,
        CancellationToken ct)
    {
        return _account.GetBalanceAsync(context, ct);
    }
}
