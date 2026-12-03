using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Numerics;
namespace iMatch.Cartera.Core;

public static class SettlementMoney
{
    public static BigInteger Parse(string value)
    {var negative=value.StartsWith('-');var text=negative?value[1..]:value;var parts=text.Split('.');if(parts.Length>2||parts.Any(x=>x.Length==0||x.Any(c=>c is <'0' or >'9'))||parts.Length==2&&parts[1].Length>8)throw new ValidationException("Total monetario histórico inválido.");return(negative?-1:1)*(BigInteger.Parse(parts[0],CultureInfo.InvariantCulture)*100000000+(parts.Length==2?BigInteger.Parse(parts[1].PadRight(8,'0'),CultureInfo.InvariantCulture):0));}
    public static decimal Decimal(BigInteger value)
    {if(BigInteger.Abs(value)>=BigInteger.Pow(10,28))throw new ValidationException("Saldo fuera del rango exacto numeric(28,8).");return(decimal)value/100000000m;}
    public static decimal Value(decimal value,int precision)
    {var units=ExactMoney.Units(value);if(units%BigInteger.Pow(10,8-precision)!=0)throw new ValidationException("El saldo excede la precisión configurada; no se redondeó.");return Decimal(units);}
}
public sealed class ExportNames
{
    public string EntityLabel{get;set;}="EntidadFinanciera";public string ProcessorLabel{get;set;}="Procesadora";
    public string EntityOrigin{get;set;}="entidad";public string ProcessorOrigin{get;set;}="procesadora";
    public string EntityIdPrefix{get;set;}="e-";public string ProcessorIdPrefix{get;set;}="p-";
}
public static class ExportContracts
{
    public static readonly string[] DataSets=["Pending","Cancellation","Automatic","ConsolidatedPending","Unified","History","ControlLog","ManualIncidents"];
    public static string DataSet(ExportProfile p)
    {
        if(p.DataSet!="")return p.DataSet;
        var fields=p.Columns.Select(x=>x.Field).ToHashSet();
        return fields.Contains("ExecutionDate")?"History":fields.Contains("Provenance")?"Unified":fields.Contains("OtherDescription")?"Automatic":fields.Contains("OtherId")?"Cancellation":fields.Contains("ProcessorDebit")?"ConsolidatedPending":"Pending";
    }
    public static List<ExportProfile> Profiles(RelationConfiguration config,bool original)
    {
        var list=original?Defaults.Exports():config.Exports.Select(x=>System.Text.Json.JsonSerializer.Deserialize<ExportProfile>(System.Text.Json.JsonSerializer.Serialize(x))!).ToList();
        foreach(var p in list){p.DataSet=DataSet(p);if(original){p.FileName=p.DataSet switch{"Pending"=>"Pendientes","Cancellation"=>"Cancelados","Automatic"=>"Conciliados","ConsolidatedPending"=>"PENDIENTES","Unified"=>"Movim_UNIFICADO","History"=>"Resumen_historico",_=>p.FileName};if(p.DataSet is "ConsolidatedPending" or "Unified")p.SortKeys=[];}}
        if(!list.Any(x=>x.DataSet=="ControlLog"))list.Add(new(){Name="Controles",FileName="log",DataSet="ControlLog",Columns=[new(){Field="Observation",Header="control"}]});
        if(!list.Any(x=>x.DataSet=="ManualIncidents"))list.Add(new(){Name="Incidencias manuales",FileName="CruceManual_log",Suffix=".txt",DataSet="ManualIncidents",Columns=[new(){Field="Observation",Header="incidencia"}]});
        return list;
    }
}
