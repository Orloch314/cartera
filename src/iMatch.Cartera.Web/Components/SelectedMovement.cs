using iMatch.Cartera.Infrastructure;
namespace iMatch.Cartera.Web.Components;
public sealed class SelectedMovement
{
    public required NormalizedMovement Movement{get;init;}
    public string Classification{get;set;}="";
}
