using System.ComponentModel.DataAnnotations;

namespace iMatch.Cartera.Core;

public sealed record ManualImportRow(int SourceRow,string Classification,string Observations,Guid[] Candidates,string Incidence);
public static class ManualFileParser
{
    public static ManualImportRow[] Parse(string text,ImportProfile profile,int precision,IReadOnlyCollection<EngineMovement> available)
    {
        var rows=CsvFormat.Parse(text,profile.Delimiter);if(rows.Count>5001)throw new ValidationException("El archivo manual admite hasta 5000 filas de detalle.");
        var index=available.GroupBy(x=>(x.Side,x.Nature,x.StartDate,x.Reference,x.Amount)).ToDictionary(x=>x.Key,x=>x.OrderBy(m=>m.Id).Select(m=>m.Id).ToArray());
        var zero=available.Where(x=>x.Amount==0).GroupBy(x=>(x.StartDate,x.Reference)).ToDictionary(x=>x.Key,x=>x.OrderBy(m=>m.Id).Select(m=>m.Id).ToArray());var output=new List<ManualImportRow>();
        for(var i=profile.HasHeader?1:0;i<rows.Count;i++)
        {
            var row=rows[i];if(row.Length!=profile.Columns.Count)throw new ValidationException($"Fila {i+1}: cantidad de columnas inválida.");
            string V(string field){var position=profile.Columns.IndexOf(field);return position>=0?row[position]:"";}
            foreach(var required in profile.Required)if(string.IsNullOrWhiteSpace(V(required)))throw new ValidationException($"Fila {i+1}: falta un campo obligatorio.");
            var date=CsvFormat.Date(V("Date"),profile.DateFormats);var reference=V("Reference");
            var slots=new[]{("Processor","D","ProcessorDebit"),("Processor","C","ProcessorCredit"),("Entity","D","EntityDebit"),("Entity","C","EntityCredit")}.Select(x=>(x.Item1,x.Item2,Amount:string.IsNullOrEmpty(V(x.Item3))?0m:CsvFormat.Money(V(x.Item3),profile,precision))).Where(x=>x.Amount!=0).ToArray();
            if(slots.Length>1)throw new ValidationException($"Fila {i+1}: solo una de las cuatro columnas monetarias puede ser distinta de cero.");
            Guid[]? candidates=[];
            if(slots.Length==0)zero.TryGetValue((date,reference),out candidates);
            else index.TryGetValue((slots[0].Item1,slots[0].Item2,date,reference,slots[0].Amount),out candidates);
            candidates??=[];var incidence=candidates.Length==0?"No se encontró un movimiento disponible.":candidates.Length>100?"Más de 100 candidatos; use la selección manual web para este caso.":candidates.Length>1||slots.Length==0?"Identificación ambigua; seleccione un ID explícitamente.":"";
            output.Add(new(i+1,V("Classification"),V("Observation"),candidates.Take(100).ToArray(),incidence));
        }
        if(output.Count<2)throw new ValidationException("El archivo debe contener al menos dos movimientos.");return output.ToArray();
    }
}
