using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;

namespace SmileTrack_MVC.Controllers;

public class ViewProxyController : Controller
{
    [HttpGet("/ViewProxy/Render/{**path}")]
    public IActionResult Render(string path)
    {
        return NotFound();
    }
}
