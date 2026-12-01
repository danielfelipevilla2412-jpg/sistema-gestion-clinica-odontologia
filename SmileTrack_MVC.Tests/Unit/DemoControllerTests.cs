using System.Linq;
using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmileTrack_MVC.Controllers;
using Xunit;

namespace SmileTrack_MVC.Tests.Unit;

public sealed class DemoControllerTests
{
    [Fact]
    public void Index_returns_the_public_demo_view_without_dependencies()
    {
        var controller = new DemoController();

        var result = Assert.IsType<ViewResult>(controller.Index());

        Assert.Equal("~/Views/Publico/demo.cshtml", result.ViewName);
        Assert.Empty(typeof(DemoController).GetConstructors().Single().GetParameters());
    }

    [Fact]
    public void Demo_route_is_anonymous_and_get_only()
    {
        var controllerType = typeof(DemoController);
        var action = controllerType.GetMethod(nameof(DemoController.Index));

        Assert.NotNull(controllerType.GetCustomAttribute<AllowAnonymousAttribute>());
        Assert.Equal("demo", controllerType.GetCustomAttribute<RouteAttribute>()?.Template);
        Assert.Equal(string.Empty, action?.GetCustomAttribute<HttpGetAttribute>()?.Template);
    }
}
