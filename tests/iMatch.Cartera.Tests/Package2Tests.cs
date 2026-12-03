using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using iMatch.Cartera.Core;
using iMatch.Cartera.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace iMatch.Cartera.Tests;

[Collection("PostgreSQL")]
public sealed class Package2Tests(PackageFixture f)
{
    private sealed record Setup(Guid Relation, Guid Version, Guid Period, RelationConfiguration Config);
    private async Task<Setup> Arrange(IServiceProvider services, ClaimsPrincipal? actor = null, Action<RelationConfiguration>? edit = null, bool publish = true)
    {
        actor ??= f.AdminA; var c = services.GetRequiredService<ConfigurationService>(); var imports = services.GetRequiredService<MovementImportService>(); var tag = Guid.NewGuid().ToString("N");
        var entity = await c.SavePartyAsync(actor, null, PartyKind.Entity, "Entidad sintética " + tag, true); var processor = await c.SavePartyAsync(actor, null, PartyKind.Processor, "Procesadora sintética " + tag, true);
        var relation = await c.CreateRelationAsync(actor, entity, processor, "TST", "Relación sintética " + tag);
        var version = (await c.VersionsAsync(actor, relation)).Single(); var config = RelationConfiguration.FromJson(version.ConfigurationJson); edit?.Invoke(config); await c.SaveDraftAsync(actor, relation, version.Id, 0, config); if (publish) await c.PublishAsync(actor, relation, version.Id, 1);
        var date = new DateOnly(2026, 1, 5); var period = await imports.CreatePeriodAsync(actor, relation, date, date.AddDays(-3), date);
        return new(relation, version.Id, period, config);
    }
    private Task<ImportedFile> Import(MovementImportService service, Setup s, string text, ImportKind kind = ImportKind.Entity, ClaimsPrincipal? actor = null) => service.ImportAsync(actor ?? f.OperatorA, s.Relation, s.Version, s.Period, kind, "sintetico.csv", new MemoryStream(Encoding.UTF8.GetBytes(text)));
    private const string Header = "tipo;fecha_inicial;fecha_final;descripcion;referencia;monto\r\n";
    private const string Detail = "C;02/01/2026;03/01/2026;Movimiento sintético;0000123;12.50\r\n";

    [Fact]
    public async Task ConfigurationTwoTenantsMultipleCurrenciesAndPermissions()
    {
        await using var scope = f.App.Services.CreateAsyncScope(); var services = scope.ServiceProvider; var c = services.GetRequiredService<ConfigurationService>(); var a = await Arrange(services); var b = await Arrange(services, f.AdminB);
        var r = (await c.RelationsAsync(f.AdminA)).Single(x => x.Id == a.Relation); var second = await c.CreateRelationAsync(f.AdminA, r.EntityId, r.ProcessorId, "TS2", "Otra moneda sintética"); Assert.NotEqual(a.Relation, second);
        Assert.DoesNotContain(await c.RelationsAsync(f.AdminA), x => x.Id == b.Relation); Assert.DoesNotContain(await c.RelationsAsync(f.AdminB), x => x.Id == a.Relation);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => c.VersionAsync(f.AdminB, a.Relation, a.Version)); await Assert.ThrowsAsync<UnauthorizedAccessException>(() => c.VersionAsync(f.Host, a.Relation, a.Version));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => c.SavePartyAsync(f.OperatorA, null, PartyKind.Entity, "Intento", true));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => c.CreateRelationAsync(f.AdminB, r.EntityId, r.ProcessorId, "TST", "Intento"));
    }

    [Fact]
    public async Task CatalogCsvManyToManySearchableStatesAndDuplicateValidation()
    {
        await using var scope = f.App.Services.CreateAsyncScope(); var c = scope.ServiceProvider.GetRequiredService<ConfigurationService>(); var s = await Arrange(scope.ServiceProvider, publish: false); var config = s.Config;
        ConfigurationService.ImportCatalog(config, "Correspondences", "descrip;asiento;activo\r\n\"Texto; con separador\";Asiento A;true\r\nTexto B;Asiento A;false\r\nTexto B;Asiento B;true\r\n");
        ConfigurationService.ImportCatalog(config, "Entity", "asiento\r\nAsiento A\r\n"); ConfigurationService.ImportCatalog(config, "Processor", "asiento;activo\r\nTexto B;false\r\n");
        Assert.Equal(3, config.Correspondences.Count); Assert.True(config.EntityCancellation); Assert.False(config.ProcessorCancellation);
        var csv = ConfigurationService.ExportCatalog(config, "Correspondences"); var copy = new RelationConfiguration(); ConfigurationService.ImportCatalog(copy, "Correspondences", csv); Assert.Equal("Texto; con separador", copy.Correspondences[0].Processor); Assert.False(copy.Correspondences[1].Active);
        await c.SaveDraftAsync(f.AdminA, s.Relation, s.Version, 1, config); await c.PublishAsync(f.AdminA, s.Relation, s.Version, 2);
        var persisted = RelationConfiguration.FromJson((await c.VersionAsync(f.AdminA, s.Relation, s.Version)).ConfigurationJson); Assert.Single(persisted.EntityCancelables); Assert.Single(persisted.ProcessorCancelables);
        config.Correspondences.Add(new() { Processor = "Texto B", Entity = "Asiento B" }); Assert.Throws<ValidationException>(() => config.Validate());
    }

    [Fact]
    public async Task PublishedVersionsAndHistoryAreImmutableInEfAndPostgres()
    {
        await using var scope = f.App.Services.CreateAsyncScope(); var c = scope.ServiceProvider.GetRequiredService<ConfigurationService>(); var s = await Arrange(scope.ServiceProvider); var access = scope.ServiceProvider.GetRequiredService<AccessService>();
        await Assert.ThrowsAsync<ValidationException>(() => c.SaveDraftAsync(f.AdminA, s.Relation, s.Version, 2, new()));
        var copy = await c.CopyAsync(f.AdminA, s.Relation, s.Version); var v = await c.VersionAsync(f.AdminA, s.Relation, copy); Assert.Equal(2, v.Number); Assert.Equal("Draft", v.State); Assert.Null(v.PublishedBy);
        await using var db = await access.OpenTenantAsync(f.AdminA, AppPermissions.Settings); var published = await db.ConfigurationVersions.SingleAsync(x => x.Id == s.Version); published.ConfigurationJson = "{}"; await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync()); db.ChangeTracker.Clear();
        await using var connection = new NpgsqlConnection(f.AppConnection); await connection.OpenAsync();
        await using var cmd = new NpgsqlCommand("UPDATE cartera.\"ConfigurationVersions\" SET \"ConfigurationJson\"='{}' WHERE \"Id\"=@id", connection); cmd.Parameters.AddWithValue("id", s.Version); var error = await Assert.ThrowsAsync<PostgresException>(() => cmd.ExecuteNonQueryAsync()); Assert.Equal("23514", error.SqlState);
        await using var del = new NpgsqlCommand("DELETE FROM cartera.\"Relations\" WHERE \"Id\"=@id", connection); del.Parameters.AddWithValue("id", s.Relation); Assert.Equal("23514", (await Assert.ThrowsAsync<PostgresException>(() => del.ExecuteNonQueryAsync())).SqlState);
        var imports = scope.ServiceProvider.GetRequiredService<MovementImportService>(); var file = await Import(imports, s, Header + Detail);
        await using var mutate = new NpgsqlCommand("UPDATE cartera.\"Movements\" SET \"Amount\"=99 WHERE \"FileId\"=@id", connection); mutate.Parameters.AddWithValue("id", file.Id); Assert.Equal("23514", (await Assert.ThrowsAsync<PostgresException>(() => mutate.ExecuteNonQueryAsync())).SqlState);
        await using var mutateFile = new NpgsqlCommand("UPDATE cartera.\"ImportedFiles\" SET \"Sha256\"='modificado' WHERE \"Id\"=@id", connection); mutateFile.Parameters.AddWithValue("id", file.Id); Assert.Equal("23514", (await Assert.ThrowsAsync<PostgresException>(() => mutateFile.ExecuteNonQueryAsync())).SqlState);
    }

    [Fact]
    public async Task StaleDraftCannotOverwriteOrPublishAnotherEditorsChanges()
    {
        await using var scope = f.App.Services.CreateAsyncScope(); var c = scope.ServiceProvider.GetRequiredService<ConfigurationService>(); var s = await Arrange(scope.ServiceProvider, publish: false);
        await c.SaveDraftAsync(f.AdminA, s.Relation, s.Version, 1, s.Config); await Assert.ThrowsAsync<ValidationException>(() => c.SaveDraftAsync(f.AdminA, s.Relation, s.Version, 1, s.Config)); await Assert.ThrowsAsync<ValidationException>(() => c.PublishAsync(f.AdminA, s.Relation, s.Version, 1));
    }

    [Fact]
    public async Task BothSidesPreserveDuplicatesZerosNegativesReferencesAndOriginalBytes()
    {
        await using var scope = f.App.Services.CreateAsyncScope(); var s = await Arrange(scope.ServiceProvider); var service = scope.ServiceProvider.GetRequiredService<MovementImportService>();
        var text = Header + Detail + Detail + "D;02/01/2026;03/01/2026;Negativo;0000;-5.25\r\nC;02/01/2026;03/01/2026;Cero;0001;0\r\nC;02/01/2026;03/01/2026;Equivalente;0002;12.5000\r\n";
        foreach (var kind in new[] { ImportKind.Entity, ImportKind.Processor })
        {
            var file = await Import(service, s, text, kind); Assert.Equal("Imported", file.Status); var rows = await service.PreviewAsync(f.OperatorA, s.Relation, file.Id); Assert.Equal(5, rows.Length); Assert.Equal(5, rows.Select(x => x.Id).Distinct().Count()); Assert.Equal("0000123", rows[0].Reference); Assert.Equal(rows[0].Amount, rows[4].Amount); Assert.Equal(-5.25m, rows[2].Amount); Assert.Equal("D", rows[2].Nature); Assert.Equal(0m, rows[3].Amount);
            var path = await service.OriginalAsync(f.OperatorA, s.Relation, file.Id); Assert.Equal(Encoding.UTF8.GetBytes(text), await File.ReadAllBytesAsync(path.Path)); Assert.Equal(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))), file.Sha256); Assert.DoesNotContain("wwwroot", path.Path);
        }
    }

    [Fact]
    public async Task SameFileReimportIsDifferentFromLegitimateRepeatedRowsEvenConcurrently()
    {
        await using var scope = f.App.Services.CreateAsyncScope(); var s = await Arrange(scope.ServiceProvider); var service = scope.ServiceProvider.GetRequiredService<MovementImportService>(); var text = Header + Detail + Detail;
        var outcomes = await Task.WhenAll(Import(service, s, text), Import(service, s, text)); Assert.Single(outcomes, x => x.Status == "Imported"); Assert.Single(outcomes, x => x.Status == "Duplicate"); Assert.Equal(2, (await service.PreviewAsync(f.OperatorA, s.Relation, outcomes.Single(x => x.Status == "Imported").Id)).Length);
    }

    [Theory]
    [InlineData("C;31/02/2026;03/03/2026;Inválido;001;1")]
    [InlineData("X;02/01/2026;03/01/2026;Inválido;001;1")]
    [InlineData("C;02/01/2026;03/01/2026;;001;1")]
    [InlineData("C;02/01/2026;03/01/2026;Inválido;001;1.00001")]
    [InlineData("C;02/01/2026;03/01/2026;Inválido;001;1,25")]
    [InlineData("C;02/01/2026;03/01/2026;Inválido;001;")]
    [InlineData("C;04/01/2026;03/01/2026;Inválido;001;1")]
    public async Task InvalidStructureLeavesNoPartialMovementPersistence(string bad)
    {
        await using var scope = f.App.Services.CreateAsyncScope(); var s = await Arrange(scope.ServiceProvider); var service = scope.ServiceProvider.GetRequiredService<MovementImportService>(); var file = await Import(service, s, Header + Detail + bad + "\r\n"); Assert.Equal("Invalid", file.Status); Assert.Empty(await service.PreviewAsync(f.OperatorA, s.Relation, file.Id)); Assert.NotEmpty(JsonSerializer.Deserialize<string[]>(file.ErrorsJson)!);
    }

    [Theory]
    [InlineData("0", "12.5", "1", 0d, 12.5, 0d)]
    [InlineData("-20", "-7.5", "1", -20d, -7.5, 0d)]
    [InlineData("20", "32.5", "1", 20d, 32.5, 0d)]
    [InlineData("0", "0", "1", 0d, 12.5, -12.5)]
    [InlineData("", "", "1", null, null, null)]
    public async Task HeaderBalancesDistinguishAbsentZeroNegativeAndWarning(string opening, string closing, string count, double? expectedOpening, double? expectedComputed, double? expectedDifference)
    {
        await using var scope = f.App.Services.CreateAsyncScope(); var s = await Arrange(scope.ServiceProvider); var service = scope.ServiceProvider.GetRequiredService<MovementImportService>(); var text = $"a;b;c;{opening};{closing};f;g;h;{count}\r\n" + Detail;
        var file = await Import(service, s, text); Assert.Equal("Imported", file.Status); Assert.Equal(expectedOpening.HasValue ? (decimal)expectedOpening : null, file.OpeningBalance); Assert.Equal(expectedComputed.HasValue ? (decimal)expectedComputed : null, file.ComputedClosing); Assert.Equal(expectedDifference.HasValue ? (decimal)expectedDifference : null, file.BalanceDifference);
        if (expectedDifference != 0 || !expectedDifference.HasValue) Assert.NotEmpty(JsonSerializer.Deserialize<string[]>(file.WarningsJson)!);
    }

    [Fact]
    public async Task DeclaredCountMismatchAndBadHeaderRejectWholeFile()
    {
        await using var scope = f.App.Services.CreateAsyncScope(); var s = await Arrange(scope.ServiceProvider); var service = scope.ServiceProvider.GetRequiredService<MovementImportService>();
        foreach (var header in new[] { "a;b;c;0;0;f;g;h;2\r\n", "a;b;c;abc;0;f;g;h;1\r\n", "a;b;c;0;0;f;g;h;-1\r\n" }) { var file = await Import(service, s, header + Detail); Assert.Equal("Invalid", file.Status); Assert.Empty(await service.PreviewAsync(f.OperatorA, s.Relation, file.Id)); }
    }

    [Fact]
    public async Task ExplicitFormatsAndGenericHistoricalTransformationAreDeterministic()
    {
        await using var scope = f.App.Services.CreateAsyncScope(); var s = await Arrange(scope.ServiceProvider, edit: c => { var p = c.Imports.Single(x => x.Kind == ImportKind.Entity); p.DecimalSeparator = ","; p.ThousandsSeparator = "."; p.DateFormats = "yyyy-MM-dd"; c.Normalizations.Add(new() { Operation = "MovePrefix", Find = "_MARCADOR", Replacement = "PREFIJO_" }); }); var service = scope.ServiceProvider.GetRequiredService<MovementImportService>();
        var file = await Import(service, s, Header + "D;2026-01-02;2026-01-03;Texto_MARCADORdescartar;000015;1.234,50\r\n"); Assert.Equal("Imported", file.Status); var row = Assert.Single(await service.PreviewAsync(f.OperatorA, s.Relation, file.Id)); Assert.Equal(1234.5m, row.Amount); Assert.Equal("PREFIJO_Texto", row.Description); Assert.Equal("Texto_MARCADORdescartar", row.RawDescription);
        Assert.Equal("_MARCADORinicio", s.Config.Normalize("_MARCADORinicio", "Description")); Assert.Equal("texto_marcador", s.Config.Normalize("texto_marcador", "Description"));
        Assert.Equal(new DateOnly(2001, 1, 2), CsvFormat.Date("2/1/01", "d/M/yy"));
    }

    [Fact]
    public async Task InitialPendingEachSideIsDurableAndCannotBeReplaced()
    {
        await using var scope = f.App.Services.CreateAsyncScope(); var s = await Arrange(scope.ServiceProvider); var service = scope.ServiceProvider.GetRequiredService<MovementImportService>();
        foreach (var kind in new[] { ImportKind.InitialEntity, ImportKind.InitialProcessor }) { var file = await Import(service, s, Header + Detail + Detail, kind); Assert.Equal("Imported", file.Status); var rows = await service.PreviewAsync(f.OperatorA, s.Relation, file.Id); Assert.Equal(2, rows.Length); Assert.All(rows, x => Assert.True(x.InitialPending)); var second = await Import(service, s, Header + Detail, kind); Assert.Equal("Invalid", second.Status); Assert.Empty(await service.PreviewAsync(f.OperatorA, s.Relation, second.Id)); }
    }

    [Fact]
    public async Task FileAndRelationScopeFailsClosedAndHostHasNoOperationalAccess()
    {
        await using var scope = f.App.Services.CreateAsyncScope(); var s = await Arrange(scope.ServiceProvider); var other = await Arrange(scope.ServiceProvider); var b = await Arrange(scope.ServiceProvider, f.AdminB); var service = scope.ServiceProvider.GetRequiredService<MovementImportService>(); var file = await Import(service, s, Header + Detail);
        Assert.Empty(await service.PreviewAsync(f.AdminB, s.Relation, file.Id)); Assert.Empty(await service.PreviewAsync(f.AdminA, other.Relation, file.Id)); await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.OriginalAsync(f.AdminB, s.Relation, file.Id)); await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.OriginalAsync(f.Host, s.Relation, file.Id)); await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.OriginalAsync(f.OperatorA, other.Relation, file.Id));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ImportAsync(f.OperatorA, b.Relation, b.Version, b.Period, ImportKind.Entity, "sintetico.csv", new MemoryStream(Encoding.UTF8.GetBytes(Header + Detail))));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ImportAsync(f.OperatorA, s.Relation, other.Version, s.Period, ImportKind.Entity, "sintetico.csv", new MemoryStream(Encoding.UTF8.GetBytes(Header + Detail))));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ImportAsync(f.OperatorA, s.Relation, s.Version, other.Period, ImportKind.Entity, "sintetico.csv", new MemoryStream(Encoding.UTF8.GetBytes(Header + Detail))));
        await using var closed = await scope.ServiceProvider.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContextAsync(); Assert.Empty(await closed.Movements.ToArrayAsync()); Assert.Empty(await closed.ConfigurationVersions.ToArrayAsync());
        using var client = await f.LoginAsync(f.EmailB); Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/imports/{s.Relation}/{file.Id}/original")).StatusCode);
        var fileB = await Import(service, b, Header + Detail, actor: f.AdminB); var fileOther = await Import(service, other, Header + Detail); Assert.Equal("Imported", fileB.Status); Assert.Equal("Imported", fileOther.Status); Assert.NotEqual(file.Id, fileB.Id);
        var originalB = await service.OriginalAsync(f.AdminB, b.Relation, fileB.Id); Assert.Contains(f.TenantB.ToString("N"), originalB.Path); Assert.DoesNotContain(f.TenantA.ToString("N"), originalB.Path);
        await using var cross = await scope.ServiceProvider.GetRequiredService<AccessService>().OpenTenantAsync(f.AdminA, AppPermissions.Settings);
        cross.Movements.Add(new() { TenantId = f.TenantB, RelationId = b.Relation, FileId = fileB.Id }); await Assert.ThrowsAsync<UnauthorizedAccessException>(() => cross.SaveChangesAsync()); cross.ChangeTracker.Clear();
        cross.Movements.Add(new() { TenantId = f.TenantA, RelationId = other.Relation, FileId = file.Id, Nature = "C", Side = "Entity", SourceRow = 999, StartDate = new(2026, 1, 2), EndDate = new(2026, 1, 2) }); var fk = await Assert.ThrowsAsync<DbUpdateException>(() => cross.SaveChangesAsync()); Assert.Equal("23503", ((PostgresException)fk.InnerException!).SqlState);
    }

    [Fact]
    public async Task BulkCopyPersistsTenThousandRowsInSingleAtomicImport()
    {
        await using var scope = f.App.Services.CreateAsyncScope(); var s = await Arrange(scope.ServiceProvider); var service = scope.ServiceProvider.GetRequiredService<MovementImportService>(); var watch = Stopwatch.StartNew(); var file = await Import(service, s, Header + string.Concat(Enumerable.Repeat(Detail, 10000))); watch.Stop(); Assert.Equal("Imported", file.Status); Assert.Equal(10000, file.RowCount);
        await using var db = await scope.ServiceProvider.GetRequiredService<AccessService>().OpenTenantAsync(f.AdminA, AppPermissions.Workspace); Assert.Equal(10000, await db.Movements.CountAsync(x => x.FileId == file.Id)); Assert.Equal(125000m, file.Credits); Assert.True(watch.Elapsed > TimeSpan.Zero);
    }

    [Fact]
    public async Task InactiveRelationAndDraftCannotImportAndPathsCannotBeSupplied()
    {
        await using var scope = f.App.Services.CreateAsyncScope(); var s = await Arrange(scope.ServiceProvider, publish: false); var service = scope.ServiceProvider.GetRequiredService<MovementImportService>(); var c = scope.ServiceProvider.GetRequiredService<ConfigurationService>();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Import(service, s, Header + Detail)); await c.PublishAsync(f.AdminA, s.Relation, s.Version, 1); await c.UpdateRelationAsync(f.AdminA, s.Relation, "Relación inactiva", false); await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Import(service, s, Header + Detail));
        await Assert.ThrowsAsync<ValidationException>(() => service.ImportAsync(f.OperatorA, s.Relation, s.Version, s.Period, ImportKind.Entity, "../ruta.csv", Stream.Null)); await Assert.ThrowsAsync<ValidationException>(() => Import(service, s, Header + Detail, ImportKind.ManualPre));
    }

    [Fact]
    public async Task ExportProfilesMapFormatSortConstantsAndRetainVerifiedShapes()
    {
        await using var scope = f.App.Services.CreateAsyncScope(); var s = await Arrange(scope.ServiceProvider, edit: c => { var p = c.Exports[0]; p.Prefix = "externo_"; p.Suffix = ".txt"; p.DateFormat = "yyyyMMdd"; p.MoneyFormat = "0.00"; p.DecimalSeparator = ","; p.Columns.Add(new() { Header = "constante", Constant = "Prueba; literal" }); });
        var c = RelationConfiguration.FromJson((await scope.ServiceProvider.GetRequiredService<ConfigurationService>().VersionAsync(f.AdminA, s.Relation, s.Version)).ConfigurationJson); c.Validate(); var rows = CsvFormat.Parse(ExportPreview.Create(c.Exports[0]), ";"); Assert.Equal(4, rows.Count); Assert.Equal("00001", rows[1][4]); Assert.Equal("0,00", rows[1][5]); Assert.Equal("20260103", rows[1][1]); Assert.Equal("Prueba; literal", rows[1][6]);
        Assert.Equal(new[] { 6, 9, 10, 8, 11, 17 }, Defaults.Exports().Select(x => x.Columns.Count)); Assert.Equal(6, c.Imports.Count);
    }

    [Fact]
    public async Task CsvQuotesEmptyFieldsEncodingAndPrecisionLimitsAreStrict()
    {
        await using var scope = f.App.Services.CreateAsyncScope(); var s = await Arrange(scope.ServiceProvider); var service = scope.ServiceProvider.GetRequiredService<MovementImportService>(); var file = await Import(service, s, Header + "C;02/01/2026;03/01/2026;\"Texto; con \"\"comillas\"\"\";;1\r\n"); Assert.Equal("Imported", file.Status); var row = Assert.Single(await service.PreviewAsync(f.OperatorA, s.Relation, file.Id)); Assert.Equal("", row.Reference); Assert.Equal("Texto; con \"comillas\"", row.Description);
        Assert.Throws<ValidationException>(() => CsvFormat.Parse("\"incompleto", ";")); Assert.Throws<ValidationException>(() => CsvFormat.Money("1.00.000", new() { ThousandsSeparator = ".", DecimalSeparator = "," }, 4)); Assert.Equal(1m, CsvFormat.Money("1.000000000", new(), 4)); Assert.Throws<ValidationException>(() => CsvFormat.Money("100000000000000000000", new(), 8));
        Assert.Throws<ValidationException>(()=>CsvFormat.Parse(string.Concat(Enumerable.Repeat("x\n",250000))+"x",";"));
        Assert.Throws<ValidationException>(()=>CsvFormat.Parse(new string(';',64),";"));
        var invalid = await service.ImportAsync(f.OperatorA, s.Relation, s.Version, s.Period, ImportKind.Processor, "bytes.csv", new MemoryStream([0xff, 0xfe, 0xff])); Assert.Equal("Invalid", invalid.Status); Assert.Empty(await service.PreviewAsync(f.OperatorA, s.Relation, invalid.Id));
    }

    [Fact]
    public async Task UploadSizeAndExtensionAreEnforcedAndEightDecimalsRemainExact()
    {
        await using var scope = f.App.Services.CreateAsyncScope(); var s = await Arrange(scope.ServiceProvider, edit: c => c.Precision = 8); var service = scope.ServiceProvider.GetRequiredService<MovementImportService>();
        var accepted = await Import(service, s, Header + "D;02/01/2026;03/01/2026;Exacto;00001;99999999999999999999.12345678\r\n"); Assert.Equal("Imported", accepted.Status); Assert.Equal(99999999999999999999.12345678m, Assert.Single(await service.PreviewAsync(f.OperatorA, s.Relation, accepted.Id)).Amount);
        await Assert.ThrowsAsync<ValidationException>(() => service.ImportAsync(f.OperatorA, s.Relation, s.Version, s.Period, ImportKind.Entity, "no-permitido.exe", Stream.Null));
        // Synthetic bytes, not a real financial file. Read in bounded chunks by the service.
        using var oversized = new MemoryStream(new byte[MovementImportService.MaximumBytes + 1]); var rejected = await service.ImportAsync(f.OperatorA, s.Relation, s.Version, s.Period, ImportKind.Processor, "grande.csv", oversized); Assert.Equal("Invalid", rejected.Status); Assert.Contains("32 MiB", rejected.ErrorsJson); Assert.Empty(await service.PreviewAsync(f.OperatorA, s.Relation, rejected.Id));
    }

    [Fact]
    public async Task LargeIntermediateSumsDoNotRoundAndOverflowNeverPersistsPartially()
    {
        await using var scope=f.App.Services.CreateAsyncScope();var s=await Arrange(scope.ServiceProvider,edit:c=>c.Precision=8);var service=scope.ServiceProvider.GetRequiredService<MovementImportService>();
        const string date=";02/01/2026;03/01/2026;Exacto;00001;";
        var closing=await Import(service,s,"a;b;c;99999999999999999999.00000001;99999999999999999998.00000002;f;g;h;2\r\n"+"C"+date+"1.00000001\r\nD"+date+"2\r\n");
        Assert.Equal("Imported",closing.Status);Assert.Equal(99999999999999999998.00000002m,closing.ComputedClosing);Assert.Equal(0m,closing.BalanceDifference);
        var offset=Header+"C"+date+"99999999999999999999.12345678\r\nC"+date+"99999999999999999999.12345678\r\nC"+date+"-99999999999999999999.12345678\r\n";
        var accepted=await Import(service,s,offset,ImportKind.Processor);Assert.Equal("Imported",accepted.Status);Assert.Equal(99999999999999999999.12345678m,accepted.Credits);
        var rejected=await Import(service,s,Header+"C"+date+"99999999999999999999.12345678\r\nC"+date+"99999999999999999999.12345678\r\n");Assert.Equal("Invalid",rejected.Status);Assert.Empty(await service.PreviewAsync(f.OperatorA,s.Relation,rejected.Id));
    }
}
