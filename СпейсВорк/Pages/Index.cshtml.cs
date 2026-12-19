using Microsoft.AspNetCore.Mvc.RazorPages;
using SpaceWork.Data;
using SpaceWork.Models;

namespace SpaceWork.Pages;

/// <summary>Загружает данные для страницы каталога.</summary>
public sealed class IndexModel(CatalogRepository catalog) : PageModel
{
    public IReadOnlyList<Space> Spaces { get; private set; } = [];

    /// <summary>Читает каталог при открытии страницы.</summary>
    public async Task OnGetAsync()
    {
        Spaces = await catalog.GetSpacesAsync(HttpContext.RequestAborted);
    }
}
