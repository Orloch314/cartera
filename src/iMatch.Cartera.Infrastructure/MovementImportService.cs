using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Numerics;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using iMatch.Cartera.Core;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NpgsqlTypes;

namespace iMatch.Cartera.Infrastructure;

public sealed class MovementImportService(AccessService access, TenantStorage storage,Microsoft.Extensions.Configuration.IConfiguration configuration)
{
    public const long MaximumBytes = 32 * 1024 * 1024;
    public long UploadLimitBytes{get; }=ReadLimit(configuration);
    private static long ReadLimit(Microsoft.Extensions.Configuration.IConfiguration configuration)
    {var configured=configuration["Imports:MaximumUploadBytes"];if(configured==null)return MaximumBytes;if(!long.TryParse(configured,out var value)||value<1024||value>512L*1024*1024)throw new InvalidOperationException("Imports:MaximumUploadBytes debe estar entre 1024 y 536870912 bytes.");return value;}
    public async Task<OperationalPeriod[]> PeriodsAsync(ClaimsPrincipal actor, Guid relation)
    { await using var db = await access.OpenTenantAsync(actor, AppPermissions.Imports); return await db.Periods.AsNoTracking().Where(x => x.RelationId == relation).OrderByDescending(x => x.ReconciliationDate).ToArrayAsync(); }
    public async Task<Guid> CreatePeriodAsync(ClaimsPrincipal actor, Guid relation, DateOnly date, DateOnly start, DateOnly end)
    {
        if (start > end) throw new ValidationException("La fecha inicial del período supera la final.");
        await using var db = await access.OpenTenantAsync(actor, AppPermissions.Imports); await ActiveRelation(db, relation);
        var p = new OperationalPeriod { TenantId = db.ScopeTenantId!.Value, RelationId = relation, ReconciliationDate = date, StartDate = start, EndDate = end, CreatedBy = ConfigurationService.Id(actor) };
        db.Add(p); ConfigurationService.Audit(db, actor, "import.period.created", p.Id.ToString()); await db.SaveChangesAsync(); return p.Id;
    }
    public async Task<ImportedFile> ImportAsync(ClaimsPrincipal actor, Guid relation, Guid version, Guid period, ImportKind kind, string originalName, Stream source, IProgress<long>? progress = null, CancellationToken ct = default)
    {
        if (kind is not (ImportKind.Entity or ImportKind.Processor or ImportKind.InitialEntity or ImportKind.InitialProcessor)) throw new ValidationException("Los cruces manuales operativos corresponden al Paquete 3.");
        if (originalName.Length is < 1 or > 200 || originalName.Contains('/') || originalName.Contains('\\') || originalName.Any(char.IsControl) || !new[] { ".csv", ".txt", ".tsv" }.Contains(Path.GetExtension(originalName).ToLowerInvariant())) throw new ValidationException("Use un archivo CSV, TXT o TSV con nombre válido.");
        await using var db = await access.OpenTenantAsync(actor, AppPermissions.Imports, ct); await ActiveRelation(db, relation);
        if(kind is ImportKind.InitialEntity or ImportKind.InitialProcessor && await db.ClosingSnapshots.AnyAsync(x=>x.RelationId==relation,ct))throw new ValidationException("La relación ya tiene histórico. Su posición inicial no se sustituye mediante importación.");
        var v = await db.ConfigurationVersions.AsNoTracking().SingleOrDefaultAsync(x => x.Id == version && x.RelationId == relation && x.State == "Published", ct) ?? throw ConfigurationService.Denied();
        if (!await db.Periods.AnyAsync(x => x.Id == period && x.RelationId == relation, ct)) throw ConfigurationService.Denied();
        var config = RelationConfiguration.FromJson(v.ConfigurationJson); config.Validate(); var profile = config.Imports.Single(x => x.Kind == kind);
        var f = new ImportedFile { TenantId = db.ScopeTenantId!.Value, RelationId = relation, VersionId = version, PeriodId = period, Kind = kind, OriginalName = originalName, ActorId = ConfigurationService.Id(actor) };
        var path = Path.Combine(await storage.GetDirectoryAsync(actor), "relations", relation.ToString("N"), "originals"); Directory.CreateDirectory(path); path = Path.Combine(path, f.Id.ToString("N"));
        db.Add(f); await db.SaveChangesAsync(ct);
        var errors = new List<string>(); var warnings = new List<string>();
        try
        {
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            await using (var target = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true))
            {
                var buffer = new byte[81920]; int read;
                while ((read = await source.ReadAsync(buffer, ct)) > 0)
                { if (f.Bytes + read > UploadLimitBytes) throw new ValidationException($"El archivo supera el límite de {UploadLimitBytes/1048576m:0.##} MiB."); await target.WriteAsync(buffer.AsMemory(0, read), ct); hash.AppendData(buffer, 0, read); f.Bytes += read; progress?.Report(f.Bytes); }
            }
            f.Sha256 = Convert.ToHexString(hash.GetHashAndReset());
            if (f.Bytes == 0) throw new ValidationException("El archivo está vacío.");
            string text; try { text = CsvFormat.GetEncoding(profile.Encoding).GetString(await File.ReadAllBytesAsync(path, ct)); } catch (System.Text.DecoderFallbackException) { throw new ValidationException("El archivo no respeta la codificación del perfil."); }
            var rows = CsvFormat.Parse(text, profile.Delimiter);
            var movements = Validate(rows, config, profile, f, errors, warnings);
            f.ErrorsJson = JsonSerializer.Serialize(errors); f.WarningsJson = JsonSerializer.Serialize(warnings);
            if (errors.Count > 0) { f.Status = "Invalid"; ConfigurationService.Audit(db, actor, "import.invalid", f.Id.ToString()); await db.SaveChangesAsync(ct); return f; }
            await access.RequireAsync(actor, AppPermissions.Imports, ct);
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var tenant = f.TenantId;
            // Serialize acceptance in this relation: hash and initial-position checks are race safe.
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM cartera.\"Relations\" WHERE \"TenantId\"={tenant} AND \"Id\"={relation} FOR UPDATE", ct);
            await ActiveRelation(db, relation);
            if (kind is ImportKind.InitialEntity or ImportKind.InitialProcessor && await db.ClosingSnapshots.AnyAsync(x=>x.RelationId==relation,ct))
            { f.Status="Invalid"; errors.Add("La relación ya tiene histórico; la posición inicial no se sustituye."); }
            else if (await db.ImportedFiles.AnyAsync(x => x.RelationId == relation && x.Kind == kind && x.Status == "Imported" && x.Sha256 == f.Sha256, ct))
            { f.Status = "Duplicate"; errors.Add("Este archivo ya fue importado para la relación y tipo seleccionados."); }
            else if (kind is ImportKind.InitialEntity or ImportKind.InitialProcessor && await db.ImportedFiles.AnyAsync(x => x.RelationId == relation && x.Kind == kind && x.Status == "Imported", ct))
            { f.Status = "Invalid"; errors.Add("La posición inicial de este lado ya fue importada. No se reemplaza ni se arrastra automáticamente."); }
            else
            {
                var connection = (NpgsqlConnection)db.Database.GetDbConnection();
                await using var copy = await connection.BeginBinaryImportAsync("COPY cartera.\"Movements\" (\"Id\",\"TenantId\",\"RelationId\",\"FileId\",\"SourceRow\",\"Side\",\"Nature\",\"StartDate\",\"EndDate\",\"RawDescription\",\"Description\",\"RawReference\",\"Reference\",\"RawAmount\",\"Amount\",\"InitialPending\") FROM STDIN (FORMAT BINARY)", ct);
                foreach (var m in movements)
                {
                    await copy.StartRowAsync(ct); await copy.WriteAsync(m.Id, NpgsqlDbType.Uuid, ct); await copy.WriteAsync(m.TenantId, NpgsqlDbType.Uuid, ct); await copy.WriteAsync(m.RelationId, NpgsqlDbType.Uuid, ct); await copy.WriteAsync(m.FileId, NpgsqlDbType.Uuid, ct); await copy.WriteAsync(m.SourceRow, NpgsqlDbType.Integer, ct);
                    await copy.WriteAsync(m.Side, NpgsqlDbType.Text, ct); await copy.WriteAsync(m.Nature, NpgsqlDbType.Text, ct); await copy.WriteAsync(m.StartDate, NpgsqlDbType.Date, ct); await copy.WriteAsync(m.EndDate, NpgsqlDbType.Date, ct);
                    await copy.WriteAsync(m.RawDescription, NpgsqlDbType.Text, ct); await copy.WriteAsync(m.Description, NpgsqlDbType.Text, ct); await copy.WriteAsync(m.RawReference, NpgsqlDbType.Text, ct); await copy.WriteAsync(m.Reference, NpgsqlDbType.Text, ct); await copy.WriteAsync(m.RawAmount, NpgsqlDbType.Text, ct); await copy.WriteAsync(m.Amount, NpgsqlDbType.Numeric, ct); await copy.WriteAsync(m.InitialPending, NpgsqlDbType.Boolean, ct);
                }
                await copy.CompleteAsync(ct); f.Status = "Imported";
            }
            f.ErrorsJson = JsonSerializer.Serialize(errors); ConfigurationService.Audit(db, actor, "import." + f.Status.ToLowerInvariant(), f.Id.ToString()); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return f;
        }
        catch (Exception e) when (e is ValidationException or OverflowException or IOException or OperationCanceledException or UnauthorizedAccessException)
        {
            // Original bytes already received are retained; invalid input never has movement rows.
            f.Status = "Invalid"; f.ErrorsJson = JsonSerializer.Serialize(new[] { e is ValidationException ? e.Message : e is OperationCanceledException ? "Carga interrumpida." : e is UnauthorizedAccessException ? "La sesión o relación ya no permite aceptar esta carga." : "No se pudo leer el archivo o sus totales exceden el rango permitido." });
            if (File.Exists(path)) { await using var content = File.OpenRead(path); f.Sha256 = Convert.ToHexString(await SHA256.HashDataAsync(content)); f.Bytes = content.Length; }
            ConfigurationService.Audit(db, actor, "import.invalid", f.Id.ToString()); await db.SaveChangesAsync(CancellationToken.None); return f;
        }
    }
    private static List<NormalizedMovement> Validate(List<string[]> rows, RelationConfiguration config, ImportProfile p, ImportedFile file, List<string> errors, List<string> warnings)
    {
        if (rows.Count == 0) throw new ValidationException("El archivo no contiene registros.");
        if (p.HasHeader)
        {
            var h = rows[0];
            if (p.ControlHeaderWidth == null || h.Length == p.ControlHeaderWidth)
            {
                string? Value(int? column) => column.HasValue && column.Value < h.Length && h[column.Value].Length > 0 ? h[column.Value] : null;
                if (Value(p.OpeningColumn) is { } opening) file.OpeningBalance = CsvFormat.Money(opening, p, config.Precision);
                if (Value(p.ClosingColumn) is { } closing) file.ClosingBalance = CsvFormat.Money(closing, p, config.Precision);
                if (Value(p.CountColumn) is { } count)
                { if (!int.TryParse(count, NumberStyles.None, CultureInfo.InvariantCulture, out var n) || n < 0) throw new ValidationException("Cantidad declarada inválida."); file.DeclaredCount = n; }
            }
        }
        var result = new List<NormalizedMovement>(); var first = p.HasHeader ? 1 : 0; file.RowCount = rows.Count - first;
        BigInteger debits = 0, credits = 0;
        for (var i = first; i < rows.Count; i++)
        {
            try
            {
                var row = rows[i]; if (row.Length != p.Columns.Count) throw new ValidationException($"Se esperaban {p.Columns.Count} columnas; se recibieron {row.Length}.");
                string V(string name) => row[p.Columns.IndexOf(name)];
                foreach (var required in p.Required) if (string.IsNullOrWhiteSpace(V(required))) throw new ValidationException($"El campo {Label(required)} es obligatorio.");
                var nature = V("Type"); if (nature is not ("D" or "C")) throw new ValidationException("El tipo debe ser D o C.");
                var start = CsvFormat.Date(V("StartDate"), p.DateFormats); var end = CsvFormat.Date(V("EndDate"), p.DateFormats); if (start > end) throw new ValidationException("Fecha inicial posterior a la final.");
                var amount = CsvFormat.Money(V("Amount"), p, config.Precision);
                var m = new NormalizedMovement { TenantId = file.TenantId, RelationId = file.RelationId, FileId = file.Id, SourceRow = i + 1, Side = file.Kind is ImportKind.Entity or ImportKind.InitialEntity ? "Entity" : "Processor", Nature = nature, StartDate = start, EndDate = end, RawDescription = V("Description"), Description = config.Normalize(V("Description"), "Description"), RawReference = V("Reference"), Reference = config.Normalize(V("Reference"), "Reference"), RawAmount = V("Amount"), Amount = amount, InitialPending = file.Kind is ImportKind.InitialEntity or ImportKind.InitialProcessor }; result.Add(m);
                if (nature == "D") debits += Scaled(amount); else credits += Scaled(amount);
            }
            catch (ValidationException e) { if (errors.Count < 100) errors.Add($"Registro {i + 1}: {e.Message}"); }
        }
        if (file.DeclaredCount is { } declared && declared != file.RowCount) errors.Add($"Cantidad declarada {declared}; calculada {file.RowCount}.");
        file.Debits = Total(debits); file.Credits = Total(credits);
        file.ComputedClosing = file.OpeningBalance is {} openingBalance ? Total(Scaled(openingBalance) + credits - debits) : null;
        file.BalanceDifference = file.ClosingBalance is {} closingBalance && file.ComputedClosing is {} computed ? Total(Scaled(closingBalance) - Scaled(computed)) : null;
        if (file.BalanceDifference is { } diff && diff != 0) warnings.Add($"Diferencia de saldo: {diff.ToString(CultureInfo.InvariantCulture)}. Requiere tratamiento operativo antes de un futuro cierre.");
        if (file.OpeningBalance == null) warnings.Add("Saldo inicial no informado; no se calculó el saldo final.");
        if (file.ClosingBalance == null) warnings.Add("Saldo final no informado; no se calculó la diferencia.");
        return result;
    }
    // Fixed-point accumulation avoids decimal's implicit rounding of large intermediate
    // sums. Domain values and persistence remain decimal/numeric(28,8), validated below.
    private static BigInteger Scaled(decimal value)
    {
        var bits=decimal.GetBits(value);
        var integer=(BigInteger)(uint)bits[0] | ((BigInteger)(uint)bits[1]<<32) | ((BigInteger)(uint)bits[2]<<64);
        var scale=(bits[3]>>16)&255;
        if(scale<=8) integer*=BigInteger.Pow(10,8-scale);
        else
        {
            integer=BigInteger.DivRem(integer,BigInteger.Pow(10,scale-8),out var remainder);
            if(remainder!=0)throw new ValidationException("El importe excede ocho decimales; no se redondeó.");
        }
        return bits[3]<0 ? -integer : integer;
    }
    private static decimal Total(BigInteger scaled)
    {
        if(BigInteger.Abs(scaled)>=BigInteger.Pow(10,28))throw new ValidationException("Los totales exceden el rango monetario admitido.");
        return (decimal)scaled/100000000m;
    }
    public static string Label(string field) => field switch { "Type" => "Tipo", "StartDate" => "Fecha inicial", "EndDate" => "Fecha final", "Description" => "Descripción", "Reference" => "Referencia", "Amount" => "Importe", "Ignore" => "Ignorar", "Date" => "Fecha", "Classification" => "Clasificación", "ProcessorDebit" => "Débito procesadora", "ProcessorCredit" => "Crédito procesadora", "EntityDebit" => "Débito entidad", "EntityCredit" => "Crédito entidad", "Observation" => "Observación", _ => field };
    private static async Task ActiveRelation(ApplicationDbContext db, Guid relation)
    { var r = await db.Relations.AsNoTracking().SingleOrDefaultAsync(x => x.Id == relation && x.Active) ?? throw ConfigurationService.Denied(); if (!await db.FinancialParties.AnyAsync(x => x.Id == r.EntityId && x.Active) || !await db.FinancialParties.AnyAsync(x => x.Id == r.ProcessorId && x.Active)) throw new ValidationException("La entidad o procesadora está inactiva."); }
    public async Task<ImportedFile[]> FilesAsync(ClaimsPrincipal actor, Guid relation)
    { await using var db = await access.OpenTenantAsync(actor, AppPermissions.Imports); return await db.ImportedFiles.AsNoTracking().Where(x => x.RelationId == relation).OrderByDescending(x => x.CreatedAtUtc).Take(100).ToArrayAsync(); }
    public async Task<NormalizedMovement[]> PreviewAsync(ClaimsPrincipal actor, Guid relation, Guid file, int page = 0, string search = "")
    { await using var db = await access.OpenTenantAsync(actor, AppPermissions.Imports); return await db.Movements.AsNoTracking().Where(x => x.RelationId == relation && x.FileId == file && (search == "" || x.Description.Contains(search) || x.Reference.Contains(search))).OrderBy(x => x.SourceRow).Skip(Math.Max(0, page) * 100).Take(100).ToArrayAsync(); }
    public async Task<(string Path, string Name)> OriginalAsync(ClaimsPrincipal actor, Guid relation, Guid file)
    { await using var db = await access.OpenTenantAsync(actor, AppPermissions.Results); var f = await db.ImportedFiles.SingleOrDefaultAsync(x => x.Id == file && x.RelationId == relation) ?? throw ConfigurationService.Denied(); return (Path.Combine(await storage.GetDirectoryAsync(actor), "relations", relation.ToString("N"), "originals", f.Id.ToString("N")), f.OriginalName); }
}
