using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using TcgStockBot.Website.Controllers;

namespace TcgStockBot.UnitTest.Website;

/// <summary>
/// What changes the bot for everybody is for the admin, checked on the server and not only hidden in the page.
/// </summary>
public sealed class AdminOnlyTests
{
    [Theory]
    [InlineData(typeof(StoreController), "SaveAsync")]
    [InlineData(typeof(StoreController), "DeleteAsync")]
    [InlineData(typeof(StoreController), "EnableAsync")]
    [InlineData(typeof(StoreController), "ProbeAsync")]
    [InlineData(typeof(StoreController), "DetectAsync")]
    [InlineData(typeof(StoreController), "TestAsync")]
    [InlineData(typeof(SettingController), "SaveAsync")]
    [InlineData(typeof(MonitorController), "PauseAsync")]
    [InlineData(typeof(MonitorController), "ResumeAsync")]
    [InlineData(typeof(AlertController), "ResetAsync")]
    [InlineData(typeof(AlertController), "ClearAsync")]
    [InlineData(typeof(NotificationController), "TestAsync")]
    [InlineData(typeof(UserController), "ListAsync")]
    [InlineData(typeof(UserController), "CreateAsync")]
    [InlineData(typeof(UserController), "DeleteAsync")]
    public void Action_NeedsTheAdmin(Type controller, string action) =>
        Assert.Equal("Admin", controller.GetMethod(action)!.GetCustomAttribute<AuthorizeAttribute>()?.Roles);

    [Fact]
    public void EveryPageNeedsASignIn_ExceptTheDoor()
    {
        var open = typeof(WebsiteBaseController).Assembly.GetTypes()
            .Where(static type => type.Name.EndsWith("Controller", StringComparison.Ordinal) && !type.IsAbstract)
            .Where(static type => type.GetCustomAttribute<AuthorizeAttribute>(inherit: true) is null)
            .Select(static type => type.Name);

        Assert.All(open, static name => Assert.Contains(name, new[] { "AccountController", "DashboardController" }));
    }
}
