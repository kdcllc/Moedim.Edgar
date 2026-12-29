using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using Microsoft.Extensions.Logging;
using Moedim.Edgar.Client;
using Moedim.Edgar.Models.Ownership;

namespace Moedim.Edgar.Services.Impl;

/// <summary>
/// Fetches and parses Section 16 ownership documents (Forms 3, 4, 5).
/// </summary>
/// <param name="client">The SEC EDGAR client</param>
/// <param name="filingIndex">The filing index service</param>
/// <param name="logger">Optional logger</param>
public sealed class OwnershipService(
    ISecEdgarClient client,
    IFilingIndexService filingIndex,
    ILogger<OwnershipService>? logger = null) : IOwnershipService
{
    private const string RootName = "ownershipDocument";

    private readonly ISecEdgarClient _client = client ?? throw new ArgumentNullException(nameof(client));
    private readonly IFilingIndexService _filingIndex = filingIndex ?? throw new ArgumentNullException(nameof(filingIndex));
    private readonly ILogger<OwnershipService>? _logger = logger;

    /// <inheritdoc/>
    public async Task<OwnershipDocument> GetOwnershipDocumentAsync(long cik, string accessionNumber, CancellationToken cancellationToken = default)
    {
        EdgarPathValidator.ValidateCik(cik, nameof(cik));
        string dashed = EdgarPathValidator.NormalizeAccessionNumber(accessionNumber, nameof(accessionNumber));

        var index = await _filingIndex.GetFilingIndexAsync(cik, dashed, cancellationToken).ConfigureAwait(false);
        var candidates = index.Items.Where(i =>
            i.Name.EndsWith(".xml", StringComparison.OrdinalIgnoreCase) && !i.Name.Contains('/'));

        XmlException? firstError = null;
        string? firstErrorUrl = null;
        foreach (var item in candidates)
        {
            _logger?.LogDebug("Fetching ownership candidate: {Url}", item.Url);
            string xml = await _client.GetAsync(item.Url, cancellationToken).ConfigureAwait(false);
            XElement? root;
            try
            {
                root = string.IsNullOrWhiteSpace(xml) ? null : XDocument.Parse(xml).Root;
            }
            catch (XmlException ex)
            {
                _logger?.LogWarning(ex, "Skipping unparsable XML {Url} in ownership filing {Accession}", item.Url, dashed);
                firstError ??= ex;
                firstErrorUrl ??= item.Url;
                continue;
            }

            if (root is null || root.Name.LocalName != RootName)
                continue;

            var parsed = ParseRoot(root);
            return new OwnershipDocument
            {
                SchemaVersion = parsed.SchemaVersion,
                DocumentType = parsed.DocumentType,
                PeriodOfReport = parsed.PeriodOfReport,
                NotSubjectToSection16 = parsed.NotSubjectToSection16,
                Issuer = parsed.Issuer,
                ReportingOwners = parsed.ReportingOwners,
                NonDerivativeTransactions = parsed.NonDerivativeTransactions,
                NonDerivativeHoldings = parsed.NonDerivativeHoldings,
                DerivativeTransactions = parsed.DerivativeTransactions,
                DerivativeHoldings = parsed.DerivativeHoldings,
                Footnotes = parsed.Footnotes,
                Remarks = parsed.Remarks,
                AccessionNumber = dashed,
                SourceUrl = item.Url
            };
        }

        if (firstError is not null)
        {
            throw new FormatException(
                $"Ownership filing {dashed}: {firstErrorUrl} is not well-formed XML and no ownershipDocument was found.", firstError);
        }

        throw new InvalidOperationException($"No ownership XML document found in filing {dashed}.");
    }

    /// <inheritdoc/>
    public OwnershipDocument ParseOwnershipDocument(string xml)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(xml);
        try
        {
            var root = XDocument.Parse(xml).Root;
            if (root is null || root.Name.LocalName != RootName)
                throw new FormatException($"XML root element is not '{RootName}'.");
            return ParseRoot(root);
        }
        catch (XmlException ex)
        {
            throw new FormatException("Unable to parse ownership XML.", ex);
        }
    }

    private static OwnershipDocument ParseRoot(XElement root)
    {
        var issuer = Child(root, "issuer");
        var ndTable = Child(root, "nonDerivativeTable");
        var dTable = Child(root, "derivativeTable");

        return new OwnershipDocument
        {
            SchemaVersion = Text(root, "schemaVersion") ?? string.Empty,
            DocumentType = Text(root, "documentType") ?? string.Empty,
            PeriodOfReport = ParseDate(Text(root, "periodOfReport")),
            NotSubjectToSection16 = ParseBool(Text(root, "notSubjectToSection16")),
            Issuer = new OwnershipIssuer
            {
                Cik = ParseLong(Text(issuer, "issuerCik")),
                Name = Text(issuer, "issuerName") ?? string.Empty,
                TradingSymbol = Text(issuer, "issuerTradingSymbol")
            },
            ReportingOwners = Children(root, "reportingOwner").Select(ParseOwner).ToList(),
            NonDerivativeTransactions = Children(ndTable, "nonDerivativeTransaction").Select(ParseNonDerivativeTransaction).ToList(),
            NonDerivativeHoldings = Children(ndTable, "nonDerivativeHolding").Select(ParseNonDerivativeHolding).ToList(),
            DerivativeTransactions = Children(dTable, "derivativeTransaction").Select(ParseDerivativeTransaction).ToList(),
            DerivativeHoldings = Children(dTable, "derivativeHolding").Select(ParseDerivativeHolding).ToList(),
            Footnotes = Children(Child(root, "footnotes"), "footnote")
                .Select(f => new OwnershipFootnote
                {
                    Id = (string?)f.Attributes().FirstOrDefault(a => a.Name.LocalName == "id") ?? string.Empty,
                    Text = f.Value.Trim()
                }).ToList(),
            Remarks = Text(root, "remarks")
        };
    }

    private static ReportingOwner ParseOwner(XElement o)
    {
        var id = Child(o, "reportingOwnerId");
        var addr = Child(o, "reportingOwnerAddress");
        var rel = Child(o, "reportingOwnerRelationship");
        return new ReportingOwner
        {
            Cik = ParseLong(Text(id, "rptOwnerCik")),
            Name = Text(id, "rptOwnerName") ?? string.Empty,
            Street1 = Text(addr, "rptOwnerStreet1"),
            Street2 = Text(addr, "rptOwnerStreet2"),
            City = Text(addr, "rptOwnerCity"),
            State = Text(addr, "rptOwnerState"),
            ZipCode = Text(addr, "rptOwnerZipCode"),
            IsDirector = ParseBool(Text(rel, "isDirector")) ?? false,
            IsOfficer = ParseBool(Text(rel, "isOfficer")) ?? false,
            IsTenPercentOwner = ParseBool(Text(rel, "isTenPercentOwner")) ?? false,
            IsOther = ParseBool(Text(rel, "isOther")) ?? false,
            OfficerTitle = Text(rel, "officerTitle"),
            OtherText = Text(rel, "otherText")
        };
    }

    private static NonDerivativeTransaction ParseNonDerivativeTransaction(XElement e)
    {
        var coding = Child(e, "transactionCoding");
        var amounts = Child(e, "transactionAmounts");
        var post = Child(e, "postTransactionAmounts");
        var nature = Child(e, "ownershipNature");
        return new NonDerivativeTransaction
        {
            SecurityTitle = Text(Child(e, "securityTitle"), "value") ?? string.Empty,
            TransactionDate = ParseDate(Text(Child(e, "transactionDate"), "value")),
            FormType = Text(coding, "transactionFormType"),
            TransactionCode = Text(coding, "transactionCode"),
            EquitySwapInvolved = ParseBool(Text(coding, "equitySwapInvolved")),
            Shares = ParseDecimal(Text(Child(amounts, "transactionShares"), "value")),
            PricePerShare = ParseDecimal(Text(Child(amounts, "transactionPricePerShare"), "value")),
            AcquiredDisposedCode = Text(Child(amounts, "transactionAcquiredDisposedCode"), "value"),
            SharesOwnedFollowingTransaction = ParseDecimal(Text(Child(post, "sharesOwnedFollowingTransaction"), "value")),
            DirectOrIndirectOwnership = Text(Child(nature, "directOrIndirectOwnership"), "value"),
            NatureOfOwnership = Text(Child(nature, "natureOfOwnership"), "value"),
            FootnoteIds = FootnoteIds(e)
        };
    }

    private static NonDerivativeHolding ParseNonDerivativeHolding(XElement e)
    {
        var post = Child(e, "postTransactionAmounts");
        var nature = Child(e, "ownershipNature");
        return new NonDerivativeHolding
        {
            SecurityTitle = Text(Child(e, "securityTitle"), "value") ?? string.Empty,
            SharesOwned = ParseDecimal(Text(Child(post, "sharesOwnedFollowingTransaction"), "value")),
            DirectOrIndirectOwnership = Text(Child(nature, "directOrIndirectOwnership"), "value"),
            NatureOfOwnership = Text(Child(nature, "natureOfOwnership"), "value"),
            FootnoteIds = FootnoteIds(e)
        };
    }

    private static DerivativeTransaction ParseDerivativeTransaction(XElement e)
    {
        var coding = Child(e, "transactionCoding");
        var amounts = Child(e, "transactionAmounts");
        var post = Child(e, "postTransactionAmounts");
        var nature = Child(e, "ownershipNature");
        var under = Child(e, "underlyingSecurity");
        return new DerivativeTransaction
        {
            SecurityTitle = Text(Child(e, "securityTitle"), "value") ?? string.Empty,
            TransactionDate = ParseDate(Text(Child(e, "transactionDate"), "value")),
            FormType = Text(coding, "transactionFormType"),
            TransactionCode = Text(coding, "transactionCode"),
            EquitySwapInvolved = ParseBool(Text(coding, "equitySwapInvolved")),
            Shares = ParseDecimal(Text(Child(amounts, "transactionShares"), "value")),
            PricePerShare = ParseDecimal(Text(Child(amounts, "transactionPricePerShare"), "value")),
            AcquiredDisposedCode = Text(Child(amounts, "transactionAcquiredDisposedCode"), "value"),
            SharesOwnedFollowingTransaction = ParseDecimal(Text(Child(post, "sharesOwnedFollowingTransaction"), "value")),
            DirectOrIndirectOwnership = Text(Child(nature, "directOrIndirectOwnership"), "value"),
            NatureOfOwnership = Text(Child(nature, "natureOfOwnership"), "value"),
            FootnoteIds = FootnoteIds(e),
            ConversionOrExercisePrice = ParseDecimal(Text(Child(e, "conversionOrExercisePrice"), "value")),
            ExerciseDate = ParseDate(Text(Child(e, "exerciseDate"), "value")),
            ExpirationDate = ParseDate(Text(Child(e, "expirationDate"), "value")),
            UnderlyingSecurityTitle = Text(Child(under, "underlyingSecurityTitle"), "value"),
            UnderlyingSecurityShares = ParseDecimal(Text(Child(under, "underlyingSecurityShares"), "value"))
        };
    }

    private static DerivativeHolding ParseDerivativeHolding(XElement e)
    {
        var post = Child(e, "postTransactionAmounts");
        var nature = Child(e, "ownershipNature");
        var under = Child(e, "underlyingSecurity");
        decimal? owned = ParseDecimal(Text(Child(post, "sharesOwnedFollowingTransaction"), "value"));
        return new DerivativeHolding
        {
            SecurityTitle = Text(Child(e, "securityTitle"), "value") ?? string.Empty,
            SharesOwned = owned,
            DirectOrIndirectOwnership = Text(Child(nature, "directOrIndirectOwnership"), "value"),
            NatureOfOwnership = Text(Child(nature, "natureOfOwnership"), "value"),
            FootnoteIds = FootnoteIds(e),
            ConversionOrExercisePrice = ParseDecimal(Text(Child(e, "conversionOrExercisePrice"), "value")),
            ExerciseDate = ParseDate(Text(Child(e, "exerciseDate"), "value")),
            ExpirationDate = ParseDate(Text(Child(e, "expirationDate"), "value")),
            UnderlyingSecurityTitle = Text(Child(under, "underlyingSecurityTitle"), "value"),
            UnderlyingSecurityShares = ParseDecimal(Text(Child(under, "underlyingSecurityShares"), "value")) ?? owned
        };
    }

    private static XElement? Child(XElement? parent, string name) =>
        parent?.Elements().FirstOrDefault(e => e.Name.LocalName == name);

    private static IEnumerable<XElement> Children(XElement? parent, string name) =>
        parent?.Elements().Where(e => e.Name.LocalName == name) ?? [];

    private static string? Text(XElement? parent, string name)
    {
        var el = Child(parent, name);
        if (el is null)
            return null;
        // Value-bearing elements wrap their text in a "value" child.
        var value = Child(el, "value");
        string text = (value ?? el).Value.Trim();
        return text.Length == 0 ? null : text;
    }

    private static IReadOnlyList<string> FootnoteIds(XElement row) =>
        row.Descendants()
            .Where(e => e.Name.LocalName == "footnoteId")
            .Select(e => (string?)e.Attributes().FirstOrDefault(a => a.Name.LocalName == "id"))
            .Where(id => !string.IsNullOrEmpty(id))
            .Select(id => id!)
            .Distinct()
            .ToList();

    private static bool? ParseBool(string? s) => s?.Trim().ToLowerInvariant() switch
    {
        "1" or "true" => true,
        "0" or "false" => false,
        _ => null
    };

    private static decimal? ParseDecimal(string? s) =>
        decimal.TryParse(s, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent, CultureInfo.InvariantCulture, out var d) ? d : null;

    private static long ParseLong(string? s) =>
        long.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out var l) ? l : 0;

    private static DateOnly? ParseDate(string? s)
    {
        if (string.IsNullOrWhiteSpace(s) || s.Length < 10)
            return null;
        return DateOnly.TryParseExact(s[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;
    }
}
