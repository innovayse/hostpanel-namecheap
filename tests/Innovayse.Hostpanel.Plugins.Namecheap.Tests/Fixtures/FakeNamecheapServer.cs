using System.Globalization;
using System.Net;
using System.Security;
using System.Text;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Tests.Fixtures;

/// <summary>
/// A fake Namecheap account at the HTTP boundary. It keeps the state of a real account (the domains it holds, their
/// settings and the transfers under way), answers the commands the plugin sends the way Namecheap's published examples
/// do,
/// and records every request. It is the only thing the tests fake: the plugin and its client are the real code.
/// </summary>
public sealed class FakeNamecheapServer : HttpMessageHandler
{
    /// <summary>The moment the fake account considers it is, so expiry dates do not depend on the clock.</summary>
    public static readonly DateTime Today = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    /// <summary>
    /// The sentence the fake puts in every error. It names a domain, as Namecheap's do, so a test can prove it never
    /// leaks.
    /// </summary>
    public const string ErrorSentence = "Namecheap says no about secret-customer.example";

    /// <summary>The format Namecheap lists dates in.</summary>
    private const string DateFormat = "MM/dd/yyyy";

    /// <summary>The fields of a contact, by their Namecheap names.</summary>
    private static readonly string[] ContactFields =
    [
        "FirstName",
        "LastName",
        "OrganizationName",
        "EmailAddress",
        "Phone",
        "Address1",
        "Address2",
        "City",
        "StateProvince",
        "PostalCode",
        "Country",
    ];

    /// <summary>The envelope namespace of a real answer.</summary>
    private const string Namespace = "http://api.namecheap.com/xml.response";

    /// <summary>The domains the account holds, by lower case name.</summary>
    private readonly Dictionary<string, FakeDomain> _domains = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The incoming transfers: the domain name and the status Namecheap lists.</summary>
    private readonly List<(string Name, string Status)> _transfers = [];

    /// <summary>The errors scripted for a command, by command name.</summary>
    private readonly Dictionary<string, string> _errors = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The requests received, in order.</summary>
    private readonly List<RecordedRequest> _requests = [];

    /// <summary>The key a request must carry, or <see langword="null"/> when any key is accepted.</summary>
    private string? _requiredKey;

    /// <summary>The next id handed to a domain.</summary>
    private int _nextId = 1000;

    /// <summary>Gets the requests received, in order.</summary>
    public IReadOnlyList<RecordedRequest> Requests => _requests;

    /// <summary>Gets the domains the account holds.</summary>
    public IReadOnlyCollection<FakeDomain> Domains => _domains.Values;

    /// <summary>
    /// Gets the names that are registered elsewhere, so a registration of them is refused as unavailable.
    /// </summary>
    public HashSet<string> TakenElsewhere { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets the names the availability check reports as premium.</summary>
    public HashSet<string> PremiumNames { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Gets or sets a name that the account comes to hold at the moment a registration of it is refused, as an order
    /// whose answer was lost does.
    /// </summary>
    public string? HoldAfterRefusal { get; set; }

    /// <summary>
    /// Gets or sets a body that replaces the next answer, or <see langword="null"/> to answer normally.
    /// </summary>
    public string? RawReply { get; set; }

    /// <summary>Gets or sets the HTTP status of every answer.</summary>
    public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;

    /// <summary>
    /// Gets or sets a value indicating whether the server is down: every request fails with a transport error.
    /// </summary>
    public bool Down { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether a registration is answered <c>OK</c> without confirming it.
    /// </summary>
    public bool LeaveRegistrationUnconfirmed { get; set; }

    /// <summary>
    /// Requires every request to carry this key; any other key is answered with an authentication error.
    /// </summary>
    /// <param name="key">The key.</param>
    public void RequireKey(string key)
    {
        _requiredKey = key;
    }

    /// <summary>Makes a command answer an error.</summary>
    /// <param name="command">The command name.</param>
    /// <param name="number">The error number.</param>
    public void FailWith(string command, string number)
    {
        _errors[command] = number;
    }

    /// <summary>Adds a domain to the account.</summary>
    /// <param name="name">The domain name.</param>
    /// <param name="expires">When the registration ends; one year from the fake's today when omitted.</param>
    /// <returns>The domain, to change its settings.</returns>
    public FakeDomain AddDomain(string name, DateTime? expires = null)
    {
        var domain = new FakeDomain(name, _nextId++, expires ?? Today.AddYears(1));
        _domains[name] = domain;
        return domain;
    }

    /// <summary>Adds an incoming transfer to the list.</summary>
    /// <param name="name">The domain name.</param>
    /// <param name="status">The status Namecheap lists, for example <c>INPROGRESS</c>.</param>
    public void AddTransfer(string name, string status)
    {
        _transfers.Add((name, status));
    }

    /// <summary>Counts the requests that carried a command.</summary>
    /// <param name="command">The command name.</param>
    /// <returns>How many requests carried it.</returns>
    public int CountOf(string command)
    {
        return _requests.Count(request => string.Equals(request.Command, command, StringComparison.OrdinalIgnoreCase));
    }

    /// <inheritdoc/>
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
        var uri = request.RequestUri ?? throw new InvalidOperationException("The request has no address.");
        var recorded = new RecordedRequest(uri.ToString(), body);
        _requests.Add(recorded);

        if (Down)
        {
            throw new HttpRequestException("The fake Namecheap server is down.");
        }

        var text = RawReply ?? Answer(recorded.Form);
        RawReply = null;
        return new HttpResponseMessage(Status) { Content = new StringContent(text, Encoding.UTF8, "text/xml") };
    }

    /// <summary>Escapes text for an XML attribute or element.</summary>
    /// <param name="value">The text.</param>
    /// <returns>The escaped text.</returns>
    private static string Esc(string? value)
    {
        return SecurityElement.Escape(value ?? string.Empty) ?? string.Empty;
    }

    /// <summary>Wraps a result in the envelope of an answer that says <c>OK</c>.</summary>
    /// <param name="command">The command.</param>
    /// <param name="result">The result element.</param>
    /// <returns>The answer.</returns>
    private static string Ok(string command, string result)
    {
        return $"<?xml version=\"1.0\" encoding=\"UTF-8\"?><ApiResponse xmlns=\"{Namespace}\" Status=\"OK\"><Errors />"
            + $"<RequestedCommand>{Esc(command)}</RequestedCommand>"
            + $"<CommandResponse Type=\"{Esc(command)}\">{result}</CommandResponse></ApiResponse>";
    }

    /// <summary>Wraps an error in the envelope of an answer that says <c>ERROR</c>.</summary>
    /// <param name="number">The error number.</param>
    /// <returns>The answer.</returns>
    private static string Error(string number)
    {
        return $"<?xml version=\"1.0\" encoding=\"UTF-8\"?><ApiResponse xmlns=\"{Namespace}\" Status=\"ERROR\">"
            + $"<Errors><Error Number=\"{Esc(number)}\">{Esc(ErrorSentence)}</Error></Errors></ApiResponse>";
    }

    /// <summary>Formats a date the way Namecheap lists it.</summary>
    /// <param name="date">The date.</param>
    /// <returns>The text.</returns>
    private static string Format(DateTime date)
    {
        return date.ToString(DateFormat, CultureInfo.InvariantCulture);
    }

    /// <summary>Reads the numbered fields <c>Name1</c>, <c>Name2</c> and so on, until one is missing.</summary>
    /// <param name="form">The request fields.</param>
    /// <param name="name">The field name without its number.</param>
    /// <returns>How many numbered fields there are.</returns>
    private static int CountNumbered(IReadOnlyDictionary<string, string> form, string name)
    {
        var count = 0;
        while (form.ContainsKey(name + (count + 1).ToString(CultureInfo.InvariantCulture)))
        {
            count++;
        }

        return count;
    }

    /// <summary>Answers one request from the fake account.</summary>
    /// <param name="form">The decoded fields of the request.</param>
    /// <returns>The body of the answer.</returns>
    private string Answer(IReadOnlyDictionary<string, string> form)
    {
        var command = form.GetValueOrDefault("Command", string.Empty);
        if (_requiredKey is not null && form.GetValueOrDefault("ApiKey") != _requiredKey)
        {
            return Error("1011102");
        }

        if (_errors.TryGetValue(command, out var scripted))
        {
            return Error(scripted);
        }

        var name = form.GetValueOrDefault(
            "DomainName") ?? string.Concat(form.GetValueOrDefault("SLD"), ".", form.GetValueOrDefault("TLD"));
        _domains.TryGetValue(name, out var domain);

        return command.ToLowerInvariant() switch
        {
            "namecheap.domains.check" => Check(form.GetValueOrDefault("DomainList") ?? string.Empty),
            "namecheap.domains.getlist" => ListDomains(form),
            "namecheap.domains.getinfo" => domain is null ? Error("2019166") : Info(domain),
            "namecheap.domains.create" => Create(form),
            "namecheap.domains.transfer.create" => TransferCreate(form),
            "namecheap.domains.transfer.getlist" => TransferList(form),
            "namecheap.domains.renew" => domain is null ? Error("2016166") : Renew(domain, form),
            "namecheap.domains.setregistrarlock" => domain is null ? Error("2019166") : ChangeLock(domain, form),
            "namecheap.domains.getcontacts" => domain is null ? Error("2019166") : Contacts(domain),
            "namecheap.domains.setcontacts" => domain is null ? Error("2019166") : SetContacts(domain, form),
            "namecheap.domains.dns.getlist" => domain is null ? Error("2019166") : Nameservers(domain),
            "namecheap.domains.dns.setcustom" => domain is null ? Error("2019166") : SetCustom(domain, form),
            "namecheap.domains.dns.setdefault" => domain is null ? Error("2019166") : SetDefault(domain),
            "namecheap.domains.dns.gethosts" => domain is null ? Error(
                "2019166") : domain.OurDns ? Hosts(domain) : Error("2030288"),
            "namecheap.domains.dns.sethosts" => domain is null ? Error(
                "2019166") : domain.OurDns ? SetHosts(domain, form) : Error("2030288"),
            "namecheap.domains.dns.getemailforwarding" => domain is null ? Error(
                "2019166") : domain.OurDns ? Forwards(domain) : Error("2030288"),
            "namecheap.domains.dns.setemailforwarding" => domain is null ? Error(
                "2019166") : domain.OurDns ? SetForwards(domain, form) : Error("2030288"),
            "namecheap.whoisguard.enable" => Privacy(form, enable: true),
            "namecheap.whoisguard.disable" => Privacy(form, enable: false),
            "namecheap.users.getpricing" => Ok(command, DefaultPricing),
            _ => Error("1010104"),
        };
    }

    /// <summary>The price list the fake answers when a test scripts none.</summary>
    private const string DefaultPricing =
        "<UserGetPricingResult><ProductType Name=\"DOMAIN\"><ProductCategory Name=\"REGISTER\"><Product Name=\"com\">"
        + "<Price Duration=\"1\" DurationType=\"YEAR\" Price=\"8.88\" Currency=\"USD\" />"
        + "</Product></ProductCategory></ProductType></UserGetPricingResult>";

    /// <summary>Answers an availability check.</summary>
    /// <param name="name">The name asked about.</param>
    /// <returns>The answer.</returns>
    private string Check(string name)
    {
        var available = !_domains.ContainsKey(name) && !TakenElsewhere.Contains(name);
        var premium = PremiumNames.Contains(name);
        return Ok(
            "namecheap.domains.check",
            $"<DomainCheckResult Domain=\"{Esc(name)}\" Available=\"{(available ? "true" : "false")}\" ErrorNo=\"0\" "
                + $"IsPremiumName=\"{(premium ? "true" : "false")}\" />");
    }

    /// <summary>Answers a page of the domain list.</summary>
    /// <param name="form">The request fields.</param>
    /// <returns>The answer.</returns>
    private string ListDomains(IReadOnlyDictionary<string, string> form)
    {
        var term = form.GetValueOrDefault("SearchTerm") ?? string.Empty;
        var matching = _domains.Values.Where(
            domain => domain.Name.Contains(
                term,
                StringComparison.OrdinalIgnoreCase)).OrderBy(domain => domain.Name, StringComparer.Ordinal).ToList();
        var size = int.Parse(form.GetValueOrDefault("PageSize") ?? "20", CultureInfo.InvariantCulture);
        var page = int.Parse(form.GetValueOrDefault("Page") ?? "1", CultureInfo.InvariantCulture);
        var entries = matching.Skip((page - 1) * size).Take(size).Select(domain =>
            $"<Domain ID=\"{domain.Id}\" Name=\"{Esc(domain.Name)}\" Expires=\"{Format(domain.Expires)}\" "
                + $"IsLocked=\"{(domain.Locked ? "true" : "false")}\" "
                + $"IsOurDNS=\"{(domain.OurDns ? "true" : "false")}\" />");
        return Ok(
            "namecheap.domains.getList",
            $"<DomainGetListResult>{string.Concat(entries)}</DomainGetListResult><Paging>"
                + $"<TotalItems>{matching.Count}</TotalItems><CurrentPage>{page}</CurrentPage>"
                + $"<PageSize>{size}</PageSize></Paging>");
    }

    /// <summary>Answers the information about one domain.</summary>
    /// <param name="domain">The domain.</param>
    /// <returns>The answer.</returns>
    private string Info(FakeDomain domain)
    {
        var guard = domain.PrivacyId is null
            ? "<Whoisguard Enabled=\"false\"><ID>0</ID></Whoisguard>"
            : $"<Whoisguard Enabled=\"{(domain.PrivacyEnabled ? "True" : "False")}\"><ID>{domain.PrivacyId}</ID>"
                + $"</Whoisguard>";
        return Ok(
            "namecheap.domains.getInfo",
            $"<DomainGetInfoResult Status=\"Ok\" ID=\"{domain.Id}\" DomainName=\"{Esc(domain.Name)}\"><DomainDetails>"
                + $"<CreatedDate>{Format(Today)}</CreatedDate><ExpiredDate>{Format(domain.Expires)}</ExpiredDate>"
                + $"</DomainDetails>{guard}</DomainGetInfoResult>");
    }

    /// <summary>Answers a registration.</summary>
    /// <param name="form">The request fields.</param>
    /// <returns>The answer.</returns>
    private string Create(IReadOnlyDictionary<string, string> form)
    {
        var name = form.GetValueOrDefault("DomainName") ?? string.Empty;
        if (_domains.ContainsKey(name) || TakenElsewhere.Contains(name))
        {
            if (string.Equals(HoldAfterRefusal, name, StringComparison.OrdinalIgnoreCase))
            {
                AddDomain(name);
            }

            return Error("3019166");
        }

        if (LeaveRegistrationUnconfirmed)
        {
            return Ok(
                "namecheap.domains.create",
                $"<DomainCreateResult Domain=\"{Esc(name)}\" Registered=\"false\" />");
        }

        var years = int.Parse(form.GetValueOrDefault("Years") ?? "1", CultureInfo.InvariantCulture);
        var domain = AddDomain(name, Today.AddYears(years));
        foreach (var field in ContactFields)
        {
            domain.Registrant[field] = form.GetValueOrDefault("Registrant" + field) ?? string.Empty;
        }

        if (form.GetValueOrDefault("AddFreeWhoisguard") == "yes")
        {
            domain.PrivacyId = (9000 + domain.Id).ToString(CultureInfo.InvariantCulture);
            domain.PrivacyEnabled = form.GetValueOrDefault("WGEnabled") == "yes";
        }

        if (form.TryGetValue("Nameservers", out var servers) && servers.Length > 0)
        {
            domain.OurDns = false;
            domain.Nameservers.Clear();
            domain.Nameservers.AddRange(servers.Split(','));
        }

        return Ok(
            "namecheap.domains.create",
            $"<DomainCreateResult Domain=\"{Esc(name)}\" Registered=\"true\" DomainID=\"{domain.Id}\" />");
    }

    /// <summary>Answers an incoming transfer order.</summary>
    /// <param name="form">The request fields.</param>
    /// <returns>The answer.</returns>
    private string TransferCreate(IReadOnlyDictionary<string, string> form)
    {
        var name = form.GetValueOrDefault("DomainName") ?? string.Empty;
        _transfers.Add((name, "INPROGRESS"));
        return Ok(
            "namecheap.domains.transfer.create",
            $"<DomainTransferCreateResult Domainname=\"{Esc(name)}\" Transfer=\"true\" "
                + $"TransferID=\"{_transfers.Count}\" />");
    }

    /// <summary>Answers a page of the transfer list.</summary>
    /// <param name="form">The request fields.</param>
    /// <returns>The answer.</returns>
    private string TransferList(IReadOnlyDictionary<string, string> form)
    {
        var term = form.GetValueOrDefault("SearchTerm") ?? string.Empty;
        var matching = _transfers.Where(
            transfer => transfer.Name.Contains(term, StringComparison.OrdinalIgnoreCase)).ToList();
        var entries = matching.Select((transfer, index) =>
            $"<Transfer ID=\"{index + 1}\" Domainname=\"{Esc(transfer.Name)}\" Status=\"{transfer.Status}\" />");
        return Ok(
            "namecheap.domains.transfer.getList",
            $"<TransferGetListResult>{string.Concat(entries)}</TransferGetListResult><Paging>"
                + $"<TotalItems>{matching.Count}</TotalItems></Paging>");
    }

    /// <summary>Answers a renewal.</summary>
    /// <param name="domain">The domain.</param>
    /// <param name="form">The request fields.</param>
    /// <returns>The answer.</returns>
    private string Renew(FakeDomain domain, IReadOnlyDictionary<string, string> form)
    {
        domain.Expires = domain.Expires.AddYears(
            int.Parse(form.GetValueOrDefault("Years") ?? "1", CultureInfo.InvariantCulture));
        return Ok(
            "namecheap.domains.renew",
            $"<DomainRenewResult DomainName=\"{Esc(domain.Name)}\" Renew=\"true\"><DomainDetails>"
                + $"<ExpiredDate>{Format(domain.Expires)}</ExpiredDate></DomainDetails></DomainRenewResult>");
    }

    /// <summary>Answers a registrar lock change.</summary>
    /// <param name="domain">The domain.</param>
    /// <param name="form">The request fields.</param>
    /// <returns>The answer.</returns>
    private string ChangeLock(FakeDomain domain, IReadOnlyDictionary<string, string> form)
    {
        domain.Locked = form.GetValueOrDefault("LockAction") == "LOCK";
        return Ok(
            "namecheap.domains.setRegistrarLock",
            $"<DomainSetRegistrarLockResult Domain=\"{Esc(domain.Name)}\" IsSuccess=\"true\" />");
    }

    /// <summary>Answers a request for the contacts.</summary>
    /// <param name="domain">The domain.</param>
    /// <returns>The answer.</returns>
    private string Contacts(FakeDomain domain)
    {
        var fields = string.Concat(domain.Registrant.Select(pair => $"<{pair.Key}>{Esc(pair.Value)}</{pair.Key}>"));
        return Ok(
            "namecheap.domains.getContacts",
            $"<DomainContactsResult Domain=\"{Esc(domain.Name)}\"><Registrant>{fields}</Registrant>"
                + $"</DomainContactsResult>");
    }

    /// <summary>Answers a contact change.</summary>
    /// <param name="domain">The domain.</param>
    /// <param name="form">The request fields.</param>
    /// <returns>The answer.</returns>
    private string SetContacts(FakeDomain domain, IReadOnlyDictionary<string, string> form)
    {
        foreach (var field in domain.Registrant.Keys.ToList().Concat(ContactFields).Distinct())
        {
            domain.Registrant[field] = form.GetValueOrDefault("Registrant" + field) ?? string.Empty;
        }

        return Ok(
            "namecheap.domains.setContacts",
            $"<DomainSetContactResult Domain=\"{Esc(domain.Name)}\" IsSuccess=\"true\" />");
    }

    /// <summary>Answers a request for the nameservers.</summary>
    /// <param name="domain">The domain.</param>
    /// <returns>The answer.</returns>
    private string Nameservers(FakeDomain domain)
    {
        var servers = string.Concat(domain.Nameservers.Select(server => $"<Nameserver>{Esc(server)}</Nameserver>"));
        return Ok(
            "namecheap.domains.dns.getList",
            $"<DomainDNSGetListResult Domain=\"{Esc(domain.Name)}\" "
                + $"IsUsingOurDNS=\"{(domain.OurDns ? "true" : "false")}\">{servers}</DomainDNSGetListResult>");
    }

    /// <summary>Answers a change to custom nameservers.</summary>
    /// <param name="domain">The domain.</param>
    /// <param name="form">The request fields.</param>
    /// <returns>The answer.</returns>
    private string SetCustom(FakeDomain domain, IReadOnlyDictionary<string, string> form)
    {
        domain.OurDns = false;
        domain.Nameservers.Clear();
        domain.Nameservers.AddRange((form.GetValueOrDefault("Nameservers") ?? string.Empty).Split(','));
        return Ok(
            "namecheap.domains.dns.setCustom",
            $"<DomainDNSSetCustomResult Domain=\"{Esc(domain.Name)}\" Updated=\"true\" />");
    }

    /// <summary>Answers a change to the account's own nameservers.</summary>
    /// <param name="domain">The domain.</param>
    /// <returns>The answer.</returns>
    private string SetDefault(FakeDomain domain)
    {
        domain.OurDns = true;
        domain.Nameservers.Clear();
        domain.Nameservers.AddRange(["dns1.registrar-servers.test", "dns2.registrar-servers.test"]);
        return Ok(
            "namecheap.domains.dns.setDefault",
            $"<DomainDNSSetDefaultResult Domain=\"{Esc(domain.Name)}\" Updated=\"true\" />");
    }

    /// <summary>Answers a request for the host records.</summary>
    /// <param name="domain">The domain.</param>
    /// <returns>The answer.</returns>
    private string Hosts(FakeDomain domain)
    {
        var hosts = string.Concat(domain.Hosts.Select(host =>
            $"<Host HostId=\"{Esc(host.Id)}\" Name=\"{Esc(host.Name)}\" Type=\"{Esc(host.Type)}\" "
                + $"Address=\"{Esc(host.Address)}\" MXPref=\"{host.MxPref ?? 10}\" TTL=\"{host.Ttl}\" />"));
        return Ok(
            "namecheap.domains.dns.getHosts",
            $"<DomainDNSGetHostsResult Domain=\"{Esc(domain.Name)}\" "
                + $"IsUsingOurDNS=\"true\">{hosts}</DomainDNSGetHostsResult>");
    }

    /// <summary>Answers a change of the whole zone.</summary>
    /// <param name="domain">The domain.</param>
    /// <param name="form">The request fields.</param>
    /// <returns>The answer.</returns>
    private string SetHosts(FakeDomain domain, IReadOnlyDictionary<string, string> form)
    {
        var count = CountNumbered(form, "HostName");
        domain.Hosts.Clear();
        for (var number = 1; number <= count; number++)
        {
            var suffix = number.ToString(CultureInfo.InvariantCulture);
            int? pref = form.TryGetValue(
                "MXPref" + suffix,
                out var text) ? int.Parse(text, CultureInfo.InvariantCulture) : null;
            domain.Hosts.Add(new NamecheapDnsHost(
                (domain.Id * 100 + number).ToString(CultureInfo.InvariantCulture),
                form["HostName" + suffix],
                form["RecordType" + suffix],
                form["Address" + suffix],
                int.Parse(form["TTL" + suffix], CultureInfo.InvariantCulture),
                pref));
        }

        return Ok(
            "namecheap.domains.dns.setHosts",
            $"<DomainDNSSetHostsResult Domain=\"{Esc(domain.Name)}\" IsSuccess=\"true\" />");
    }

    /// <summary>Answers a request for the forwarding rules.</summary>
    /// <param name="domain">The domain.</param>
    /// <returns>The answer.</returns>
    private string Forwards(FakeDomain domain)
    {
        var rules = string.Concat(
            domain.Forwards.Select(
                rule => $"<Forward mailbox=\"{Esc(rule.Mailbox)}\">{Esc(rule.ForwardTo)}</Forward>"));
        return Ok(
            "namecheap.domains.dns.getEmailForwarding",
            $"<DomainDNSGetEmailForwardingResult Domain=\"{Esc(domain.Name)}\">{rules}"
                + "</DomainDNSGetEmailForwardingResult>");
    }

    /// <summary>Answers a change of the forwarding rules.</summary>
    /// <param name="domain">The domain.</param>
    /// <param name="form">The request fields.</param>
    /// <returns>The answer.</returns>
    private string SetForwards(FakeDomain domain, IReadOnlyDictionary<string, string> form)
    {
        var count = CountNumbered(form, "MailBox");
        domain.Forwards.Clear();
        for (var number = 1; number <= count; number++)
        {
            var suffix = number.ToString(CultureInfo.InvariantCulture);
            domain.Forwards.Add(new NamecheapEmailForward(form["MailBox" + suffix], form["ForwardTo" + suffix]));
        }

        return Ok(
            "namecheap.domains.dns.setEmailForwarding",
            $"<DomainDNSSetEmailForwardingResult Domain=\"{Esc(domain.Name)}\" IsSuccess=\"true\" />");
    }

    /// <summary>Answers a privacy switch.</summary>
    /// <param name="form">The request fields.</param>
    /// <param name="enable">Whether the command switches privacy on.</param>
    /// <returns>The answer.</returns>
    private string Privacy(IReadOnlyDictionary<string, string> form, bool enable)
    {
        var domain = _domains.Values.FirstOrDefault(
            candidate => candidate.PrivacyId == form.GetValueOrDefault("WhoisguardID"));
        if (domain is null)
        {
            return Error("2011331");
        }

        if (enable && string.IsNullOrWhiteSpace(form.GetValueOrDefault("ForwardedToEmail")))
        {
            return Error("2011369");
        }

        domain.PrivacyEnabled = enable;
        var element = enable ? "WhoisguardEnableResult" : "WhoisguardDisableResult";
        return Ok(
            enable ? "namecheap.whoisguard.enable" : "namecheap.whoisguard.disable",
            $"<{element} DomainName=\"{Esc(domain.Name)}\" IsSuccess=\"true\" />");
    }
}
