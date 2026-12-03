using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace iMatch.Cartera.Core;

public enum PartyKind { Entity, Processor }
public enum ImportKind { Entity, Processor, InitialEntity, InitialProcessor, ManualPre, ManualPost }
public sealed class Correspondence
{
    public string Processor { get; set; } = "";
    public string Entity { get; set; } = "";
    public bool Active { get; set; } = true;
}
public sealed class Cancelable
{
    public string Description { get; set; } = "";
    public bool Active { get; set; } = true;
}
public sealed class NormalizationRule
{
    public string Target { get; set; } = "Description";
    public string Operation { get; set; } = "Trim";
    public string Find { get; set; } = "";
    public string Replacement { get; set; } = "";
    public bool PositiveIndexOnly { get; set; } = true;
}
public sealed class ImportProfile
{
    public ImportKind Kind { get; set; }
    public string Delimiter { get; set; } = ";";
    public string Encoding { get; set; } = "utf-8";
    public bool HasHeader { get; set; } = true;
    // Zero-based positions. Legacy only interprets 4, 5 and 9 in a nine-field header.
    public int? ControlHeaderWidth { get; set; } = 9;
    public int? OpeningColumn { get; set; } = 3;
    public int? ClosingColumn { get; set; } = 4;
    public int? CountColumn { get; set; } = 8;
    public List<string> Columns { get; set; } = ["Type", "StartDate", "EndDate", "Description", "Reference", "Amount"];
    public List<string> Required { get; set; } = ["Type", "StartDate", "EndDate", "Description", "Amount"];
    public string DateFormats { get; set; } = "dd/MM/yyyy|d/M/yy|ddMMyyyy|dMMyyyy";
    public string DecimalSeparator { get; set; } = ".";
    public string ThousandsSeparator { get; set; } = "";
}
public sealed class ExportColumn
{
    public string Field { get; set; } = "Description";
    public string Header { get; set; } = "descripcion";
    public string? Constant { get; set; }
}
public sealed class ExportProfile
{
    public string DataSet{get;set;}="";
    public string DateTimeFormat{get;set;}="dd/MM/yyyy HH:mm:ss";
    public bool EmitBom{get;set;}
    public string Name { get; set; } = "Pendientes";
    public string FileName { get; set; } = "pendientes";
    public string Prefix { get; set; } = "";
    public string Suffix { get; set; } = ".csv";
    public string Delimiter { get; set; } = ";";
    public string Encoding { get; set; } = "utf-8";
    public bool HasHeader { get; set; } = true;
    public string DateFormat { get; set; } = "dd/MM/yyyy";
    public string MoneyFormat { get; set; } = "0.############################";
    public string DecimalSeparator { get; set; } = ".";
    public string ThousandsSeparator { get; set; } = "";
    public List<string> SortKeys { get; set; } = ["StartDate", "Id"];
    public List<ExportColumn> Columns { get; set; } = [];
}
public sealed class RelationConfiguration
{
    public ExportNames ExportNames{get;set;}=new();
    public bool DualAuthorization { get; set; }
    public bool BalanceByClassification { get; set; }
    public bool EntityCancellation { get; set; } = true;
    public bool ProcessorCancellation { get; set; }
    public int Precision { get; set; } = 4;
    public List<Correspondence> Correspondences { get; set; } = [];
    public List<Cancelable> EntityCancelables { get; set; } = [];
    public List<Cancelable> ProcessorCancelables { get; set; } = [];
    public List<NormalizationRule> Normalizations { get; set; } = [];
    public List<ImportProfile> Imports { get; set; } = Defaults.Imports();
    public List<ExportProfile> Exports { get; set; } = Defaults.Exports();
    public string ToJson() => JsonSerializer.Serialize(this);
    public static RelationConfiguration FromJson(string value) => JsonSerializer.Deserialize<RelationConfiguration>(value) ?? throw new ValidationException("Configuración vacía.");
    public void Validate()
    {
        if(new[]{ExportNames.EntityLabel,ExportNames.ProcessorLabel,ExportNames.EntityOrigin,ExportNames.ProcessorOrigin,ExportNames.EntityIdPrefix,ExportNames.ProcessorIdPrefix}.Any(x=>string.IsNullOrWhiteSpace(x)||x.Length>100||x.Any(char.IsControl)||x.IndexOfAny(['/', '\\',':','*','?','"','<','>','|'])>=0))throw new ValidationException("Parámetros externos de exportación inválidos.");
        if (Precision is < 0 or > 8) throw new ValidationException("La precisión debe estar entre 0 y 8 decimales.");
        if (Correspondences.Any(x => string.IsNullOrWhiteSpace(x.Processor) || string.IsNullOrWhiteSpace(x.Entity) || x.Processor.Length > 1000 || x.Entity.Length > 1000)) throw new ValidationException("Complete ambas descripciones (máximo 1000 caracteres).");
        if (Correspondences.GroupBy(x => (x.Processor, x.Entity)).Any(x => x.Count() > 1)) throw new ValidationException("Hay combinaciones de correspondencias duplicadas.");
        foreach (var list in new[] { EntityCancelables, ProcessorCancelables })
            if (list.Any(x => string.IsNullOrWhiteSpace(x.Description) || x.Description.Length > 1000) || list.GroupBy(x => x.Description, StringComparer.Ordinal).Any(x => x.Count() > 1)) throw new ValidationException("Hay cancelables vacíos o duplicados.");
        if (Imports.Count != 6 || Imports.Select(x => x.Kind).Distinct().Count() != 6 || Imports.Any(x => !Enum.IsDefined(x.Kind))) throw new ValidationException("Debe existir un perfil por cada uno de los seis tipos.");
        foreach (var p in Imports)
        {
            CsvFormat.Validate(p.Delimiter, p.Encoding, p.DecimalSeparator, p.ThousandsSeparator);
            var manual = p.Kind is ImportKind.ManualPre or ImportKind.ManualPost;
            var allowed = manual ? Defaults.ManualFields : Defaults.MovementFields;
            if (p.Columns.Count is < 1 or > 64 || p.Columns.Where(x => x != "Ignore").Distinct().Count() != p.Columns.Count(x => x != "Ignore") || p.Columns.Any(x => x != "Ignore" && !allowed.Contains(x)) || p.Required.Any(x => x == "Ignore" || !p.Columns.Contains(x))) throw new ValidationException("Revise posiciones y campos obligatorios del perfil.");
            if (!manual && Defaults.MovementFields.Any(x => !p.Columns.Contains(x))) throw new ValidationException("El perfil de movimientos debe mapear sus seis campos.");
            if (!manual && new[] { "Type", "StartDate", "EndDate", "Amount" }.Any(x => !p.Required.Contains(x))) throw new ValidationException("Tipo, fechas e importe son obligatorios.");
            if (string.IsNullOrWhiteSpace(p.DateFormats)) throw new ValidationException("Indique formatos explícitos de fecha.");
            foreach (var f in p.DateFormats.Split('|')) { try { _ = DateOnly.FromDateTime(DateTime.Today).ToString(f, CultureInfo.InvariantCulture); } catch (FormatException) { throw new ValidationException("Formato de fecha inválido."); } }
            if (p.ControlHeaderWidth is < 1 or > 64 || new[] { p.OpeningColumn, p.ClosingColumn, p.CountColumn }.Any(x => x is < 0 or > 63 || x != null && p.ControlHeaderWidth != null && x >= p.ControlHeaderWidth)) throw new ValidationException("Posición de control fuera de la cabecera.");
        }
        if (Normalizations.Count > 100 || Normalizations.Any(x => x.Find.Length > 1000 || x.Replacement.Length > 1000)) throw new ValidationException("Se admiten hasta 100 transformaciones, con parámetros de hasta 1000 caracteres.");
        foreach (var r in Normalizations)
            if (r.Target is not ("Description" or "Reference") || r.Operation is not ("Trim" or "Upper" or "Lower" or "Replace" or "MovePrefix") || r.Operation is "Replace" or "MovePrefix" && string.IsNullOrEmpty(r.Find)) throw new ValidationException("Transformación inválida. Reemplazar y mover prefijo requieren un texto literal.");
        if (Exports.Count == 0 || Exports.GroupBy(x => x.Name).Any(x => x.Count() > 1)) throw new ValidationException("Los perfiles de salida requieren nombres únicos.");
        foreach (var p in Exports)
        {
            if(p.DataSet!=""&&!ExportContracts.DataSets.Contains(p.DataSet))throw new ValidationException("Conjunto de datos de exportación inválido.");
            CsvFormat.Validate(p.Delimiter, p.Encoding, p.DecimalSeparator, p.ThousandsSeparator);
            if (string.IsNullOrWhiteSpace(p.Name) || (p.Prefix + p.FileName + p.Suffix).IndexOfAny(['/', '\\', ':', '*', '?', '"', '<', '>', '|', '\r', '\n']) >= 0 || p.FileName.Length == 0) throw new ValidationException("Nombre de exportación inválido.");
            if (p.Columns.Count is < 1 or > 64 || p.Columns.Any(x => x.Constant == null && !Defaults.ExportFields.Contains(x.Field)) || p.SortKeys.Any(x => !Defaults.ExportFields.Contains(x))) throw new ValidationException("Mapeo u ordenamiento de salida inválido.");
            try { _ = DateOnly.FromDateTime(DateTime.Today).ToString(p.DateFormat, CultureInfo.InvariantCulture); _ = 12.34m.ToString(p.MoneyFormat, CultureInfo.InvariantCulture); _ = DateTimeOffset.UtcNow.ToString(p.DateTimeFormat,CultureInfo.InvariantCulture); } catch (FormatException) { throw new ValidationException("Formato de salida inválido."); }
        }
    }
    public string Normalize(string raw, string target)
    {
        foreach (var r in Normalizations.Where(x => x.Target == target))
        {
            raw = r.Operation switch
            {
                "Trim" => raw.Trim(),
                "Upper" => raw.ToUpperInvariant(),
                "Lower" => raw.ToLowerInvariant(),
                "Replace" => raw.Replace(r.Find, r.Replacement, StringComparison.Ordinal),
                "MovePrefix" => Move(raw, r),
                _ => raw
            };
            if (raw.Length > 4000) throw new ValidationException("La normalización excede 4000 caracteres.");
        }
        return raw;
    }
    private static string Move(string value, NormalizationRule r)
    { var i = value.IndexOf(r.Find, StringComparison.Ordinal); return i >= (r.PositiveIndexOnly ? 1 : 0) ? r.Replacement + value[..i] : value; }
}
public static class Defaults
{
    public static readonly string[] MovementFields = ["Type", "StartDate", "EndDate", "Description", "Reference", "Amount"];
    public static readonly string[] ManualFields = ["Date", "Classification", "Reference", "Description", "ProcessorDebit", "ProcessorCredit", "EntityDebit", "EntityCredit", "Observation"];
    public static readonly string[] ExportFields = ["Id", "OtherId", "Side", "Type", "OtherType", "StartDate", "EndDate", "OtherDate", "Description", "OtherDescription", "Reference", "Amount", "Credit", "Debit", "ProcessorDebit", "ProcessorCredit", "EntityDebit", "EntityCredit", "Classification", "Origin", "Provenance", "State", "Pair", "EqualReference", "EqualDescription", "EqualAmount", "Observation", "ExecutionDate", "Prefix", "ProcessorOpening", "EntityOpening", "ProcessorClosing", "EntityClosing", "ProcessorCanceled", "EntityCanceled", "ProcessorReconciled", "EntityReconciled", "ProcessorPending", "EntityPending", "Files"];
    public static List<ImportProfile> Imports() => Enum.GetValues<ImportKind>().Select(k => new ImportProfile { Kind = k, Columns = k is ImportKind.ManualPre or ImportKind.ManualPost ? [.. ManualFields] : [.. MovementFields], Required = k is ImportKind.ManualPre or ImportKind.ManualPost ? ["Date", "Classification"] : ["Type", "StartDate", "EndDate", "Description", "Amount"], ControlHeaderWidth = k is ImportKind.ManualPre or ImportKind.ManualPost ? null : 9, OpeningColumn = k is ImportKind.ManualPre or ImportKind.ManualPost ? null : 3, ClosingColumn = k is ImportKind.ManualPre or ImportKind.ManualPost ? null : 4, CountColumn = k is ImportKind.ManualPre or ImportKind.ManualPost ? null : 8 }).ToList();
    public static List<ExportProfile> Exports() => [
        Export("Pendientes", "pendientes", MovementFields, ["tipo","fecha_inicial","fecha_final","descripcion","referencia","monto"]),
        Export("Cancelaciones", "cancelaciones", ["Id","OtherId","EqualReference","EqualDescription","EqualAmount","Type","OtherType","StartDate","OtherDate"], ["a_id","b_id","igual_referencia","igual_descripcion","igual_monto","a_tipo","b_tipo","a_fecha","b_fecha"]),
        Export("Conciliados", "conciliados", ["Id","OtherId","EqualReference","EqualAmount","Description","OtherDescription","Type","OtherType","StartDate","OtherDate"], ["procesadora_id","entidad_id","igual_referencia","igual_monto","procesadora_descripcion","entidad_asiento","procesadora_tipo","entidad_tipo","procesadora_fecha","entidad_fecha"]),
        Export("Pendientes consolidados", "pendientes_consolidados", ["StartDate","Classification","Reference","Description","ProcessorDebit","ProcessorCredit","EntityDebit","EntityCredit"], ["fecha","clasif","referencia","descripcion","procesadora_debito","procesadora_credito","entidad_debito","entidad_credito"]),
        Export("Unificado", "unificado", ["Origin","Id","StartDate","Provenance","Description","Reference","Amount","Credit","Debit","State","Pair"], ["origen","id","fecha","movim","descripcion","referencia","monto","credito","debito","estado","par"]),
        Export("Resumen histórico", "resumen_historico", ["ExecutionDate","Prefix","ProcessorOpening","EntityOpening","ProcessorClosing","EntityClosing","ProcessorCanceled","EntityCanceled","ProcessorReconciled","EntityReconciled","ProcessorPending","EntityPending","ProcessorCredit","EntityCredit","ProcessorDebit","EntityDebit","Files"], ["fecha_ejec","prefijo","procesadora_saldo_inic","entidad_saldo_inic","procesadora_saldo_fin","entidad_saldo_fin","procesadora_cancel","entidad_cancel","procesadora_concil","entidad_concil","procesadora_pend","entidad_pend","procesadora_credito","entidad_credito","procesadora_debito","entidad_debito","archivos_involucrados"])
    ];
    private static ExportProfile Export(string name, string file, string[] fields, string[] headers) => new() { Name = name, FileName = file, SortKeys = ["Id"], Columns = fields.Select((f, i) => new ExportColumn { Field = f, Header = headers[i] }).ToList() };
}

public static class CsvFormat
{
    public static void Validate(string delimiter, string encoding, string dec, string thousands)
    {
        if (delimiter.Length != 1 || delimiter[0] is '"' or '\r' or '\n' or '\0') throw new ValidationException("Delimitador inválido (un carácter).");
        _ = GetEncoding(encoding);
        if (dec is not ("." or ",") || thousands.Length > 1 || thousands == dec || thousands.Length == 1 && thousands is not ("." or "," or " ")) throw new ValidationException("Separadores decimales o de miles inválidos.");
    }
    public static Encoding GetEncoding(string name) => name.ToLowerInvariant() switch
    { "utf-8" => new UTF8Encoding(false, true), "utf-16" => new UnicodeEncoding(false, true, true), "latin1" => Encoding.GetEncoding(28591, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback), _ => throw new ValidationException("Codificaciones admitidas: utf-8, utf-16 y latin1.") };
    public static List<string[]> Parse(string text, string delimiter)
    {
        if (delimiter.Length != 1) throw new ValidationException("Delimitador inválido.");
        var rows = new List<string[]>(); var row = new List<string>(); var field = new StringBuilder(); var quoted = false; var closed = false;
        text = text.TrimStart('\uFEFF');
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (quoted) { if (c == '"') { if (i + 1 < text.Length && text[i + 1] == '"') { field.Append('"'); i++; } else { quoted = false; closed = true; } } else field.Append(c); }
            else if (c == delimiter[0] || c is '\r' or '\n')
            { row.Add(field.ToString()); field.Clear(); closed = false; if (c != delimiter[0]) { if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++; rows.Add(row.ToArray()); row.Clear(); } }
            else if (c == '"') { if (field.Length != 0 || closed) throw new ValidationException("Comillas CSV fuera de posición."); quoted = true; }
            else { if (closed) throw new ValidationException("Texto después del cierre de comillas CSV."); field.Append(c); }
            if (field.Length > 4000 || row.Count > 64 || rows.Count > 250000) throw new ValidationException("El archivo supera los límites de filas, columnas o longitud de campo.");
        }
        if (quoted) throw new ValidationException("Comillas CSV sin cerrar.");
        if (field.Length > 0 || row.Count > 0 || closed) { row.Add(field.ToString()); rows.Add(row.ToArray()); }
        if(rows.Count>250000 || rows.Any(x=>x.Length>64))throw new ValidationException("El archivo supera los límites de filas o columnas.");
        return rows;
    }
    public static string Write(IEnumerable<IEnumerable<string>> rows, string delimiter) => string.Join("\r\n", rows.Select(row => string.Join(delimiter, row.Select(x => "\"" + x.Replace("\"", "\"\"") + "\"")))) + "\r\n";
    public static decimal Money(string raw, ImportProfile p, int precision)
    {
        // Strict grouping and ASCII digits; no culture-dependent inference or rounding.
        var s = raw.Trim(); var unsigned = s.StartsWith('-') || s.StartsWith('+') ? s[1..] : s;
        var parts = unsigned.Split(p.DecimalSeparator);
        if (parts.Length > 2 || parts[0].Length == 0 || parts.Length == 2 && parts[1].Length == 0) throw new ValidationException("Importe inválido.");
        var groups = p.ThousandsSeparator.Length == 0 ? [parts[0]] : parts[0].Split(p.ThousandsSeparator);
        if (groups.Length > 1 && (groups[0].Length is < 1 or > 3 || groups.Skip(1).Any(x => x.Length != 3))) throw new ValidationException("Agrupación de miles inválida.");
        if (groups.Any(x => x.Length == 0 || x.Any(c => c is < '0' or > '9')) || parts.Length == 2 && parts[1].Any(c => c is < '0' or > '9')) throw new ValidationException("Importe inválido.");
        var fraction = parts.Length == 2 ? parts[1] : "";
        if (fraction.TrimEnd('0').Length > precision) throw new ValidationException($"El importe excede {precision} decimales; no se redondeó.");
        var canonical = (s.StartsWith('-') ? "-" : "") + string.Concat(groups) + (fraction.Length > 0 ? "." + fraction : "");
        if (!decimal.TryParse(canonical, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var result) || Math.Abs(result) >= 100000000000000000000m) throw new ValidationException("Importe fuera del rango admitido.");
        return result;
    }
    public static DateOnly Date(string raw, string formats)
    {
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone(); culture.DateTimeFormat.Calendar.TwoDigitYearMax = 2099;
        if (!DateOnly.TryParseExact(raw, formats.Split('|'), culture, DateTimeStyles.None, out var d)) throw new ValidationException("Fecha inválida para los formatos del perfil.");
        return d;
    }
}
