// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Device.I2c;
using Am2320.Tests;
using UnitsNet;
using Xunit;

namespace Iot.Device.Am2320.Tests
{
    public sealed class Am2320Tests
    {
        [Theory]
        [InlineData(0x0000, 0)]
        [InlineData(0x00FA, 25.0)]
        [InlineData(0x0320, 80.0)]
        [InlineData(0x8001, -0.1)]
        [InlineData(0x8065, -10.1)] // The example of the datasheet
        [InlineData(0x8190, -40.0)]
        public void ReadTemperature(int register, double expectedDegreesCelsius)
        {
            using Am2320 am2320 = new(new SimulatedAm2320(new I2cConnectionSettings(1, Am2320.DefaultI2cAddress), 0x01F4, (ushort)register));

            Assert.True(am2320.TryReadTemperature(out Temperature temperature));
            Assert.Equal(expectedDegreesCelsius, temperature.DegreesCelsius, 5);
            Assert.True(am2320.TryReadHumidity(out RelativeHumidity humidity));
            Assert.Equal(50.0, humidity.Percent, 5);
        }
    }
}
