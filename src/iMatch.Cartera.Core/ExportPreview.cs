using System.Globalization;

namespace iMatch.Cartera.Core;

public static class ExportPreview
{
    // Only synthetic data. Confirmed reconciliation output belongs to P4.
    public static string Create(ExportProfile profile)
    {
        var date = new DateOnly(2026, 1, 2);
        Dictionary<string, object> Row(int n, decimal amount, string type) => new() { ["Id"] = n, ["OtherId"] = n + 10, ["Side"] = "Entity", ["Type"] = type, ["OtherType"] = "C", ["StartDate"] = date.AddDays(n), ["EndDate"] = date.AddDays(n), ["OtherDate"] = date, ["Description"] = "Movimiento sintético " + n, ["OtherDescription"] = "Contrapartida sintética", ["Reference"] = "0000" + n, ["Amount"] = amount, ["Credit"] = type == "C" ? amount : 0m, ["Debit"] = type == "D" ? amount : 0m, ["ProcessorDebit"] = 0m, ["ProcessorCredit"] = 0m, ["EntityDebit"] = type == "D" ? amount : 0m, ["EntityCredit"] = type == "C" ? amount : 0m, ["Classification"] = "SINTETICA", ["Origin"] = "actual", ["State"] = "pendiente", ["Pair"] = "", ["EqualReference"] = "1", ["EqualDescription"] = "1", ["EqualAmount"] = "1", ["Observation"] = "Vista previa" };
        IEnumerable<Dictionary<string, object>> records = new[] { Row(2, -12.50m, "D"), Row(1, 0m, "C"), Row(3, 125m, "C") };
        foreach (var r in records) { r["Provenance"] = "actual"; r["Origin"] = "entidad"; r["ExecutionDate"] = date; r["Prefix"] = "sintetico"; r["Files"] = "sintetico.csv"; foreach (var f in Defaults.ExportFields) if (!r.ContainsKey(f)) r[f] = 0m; }
        IOrderedEnumerable<Dictionary<string, object>>? ordered = null;
        foreach (var key in profile.SortKeys) ordered = ordered == null ? records.OrderBy(x => x[key]) : ordered.ThenBy(x => x[key]);
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone(); culture.NumberFormat.NumberDecimalSeparator = profile.DecimalSeparator; culture.NumberFormat.NumberGroupSeparator = profile.ThousandsSeparator;
        string Format(object v) => v switch { DateOnly d => d.ToString(profile.DateFormat, CultureInfo.InvariantCulture), decimal m => m.ToString(profile.MoneyFormat, culture), _ => Convert.ToString(v, CultureInfo.InvariantCulture) ?? "" };
        var rows = (ordered ?? records).Select(r => profile.Columns.Select(c => c.Constant ?? Format(r[c.Field])));
        if (profile.HasHeader) rows = new[] { profile.Columns.Select(x => x.Header) }.Concat(rows);
        return CsvFormat.Write(rows, profile.Delimiter);
    }
}
