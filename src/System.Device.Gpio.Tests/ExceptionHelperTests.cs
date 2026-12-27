// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Xunit;

namespace System.Device.Gpio.Tests;

public class ExceptionHelperTests
{
    [Fact]
    public void LibGpiodNotInstalledMessageLinksToInstallationGuide()
    {
        var assembly = typeof(GpioController).Assembly;
        var resourceType = assembly.GetType("System.Device.Gpio.ExceptionResource", throwOnError: true)!;
        var helperType = assembly.GetType("System.Device.Gpio.ExceptionHelper", throwOnError: true)!;
        var resource = Enum.Parse(resourceType, "LibGpiodNotInstalled");
        var factory = helperType.GetMethod("GetPlatformNotSupportedException", new[] { resourceType })!;

        var exception = Assert.IsType<PlatformNotSupportedException>(factory.Invoke(null, new[] { resource }));
        Assert.Contains("Install libgpiod", exception.Message);
        Assert.Contains("https://github.com/dotnet/iot/blob/main/Documentation/gpio-linux-libgpiod.md", exception.Message);
    }
}
