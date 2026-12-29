// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Buffers.Binary;
using System.Device.I2c;
using Xunit;

namespace Iot.Device.Rtc.Tests
{
    public sealed class Ds3231Tests
    {
        [Theory]
        [InlineData(0xD800, -40.0)]
        [InlineData(0xFB40, -4.75)]
        [InlineData(0xFFC0, -0.25)]
        [InlineData(0x0000, 0.0)]
        [InlineData(0x1940, 25.25)]
        [InlineData(0x5500, 85.0)]
        public void TemperatureReadsSignedQuarterDegrees(ushort temperatureRegister, double expectedDegreesCelsius)
        {
            using var rtc = new Ds3231(new SimulatedDs3231(temperatureRegister));

            Assert.Equal(expectedDegreesCelsius, rtc.Temperature.DegreesCelsius);
        }

        private sealed class SimulatedDs3231 : I2cSimulatedDeviceBase
        {
            private readonly ushort _temperatureRegister;

            public SimulatedDs3231(ushort temperatureRegister)
                : base(new I2cConnectionSettings(1, Ds3231.DefaultI2cAddress))
            {
                _temperatureRegister = temperatureRegister;
            }

            public override void WriteRead(byte[] inputBuffer, byte[] outputBuffer)
            {
                if (inputBuffer.Length > 0)
                {
                    CurrentRegister = Assert.Single(inputBuffer);
                }

                if (outputBuffer.Length > 0)
                {
                    Assert.Equal(0x11, CurrentRegister);
                    Assert.Equal(2, outputBuffer.Length);
                    BinaryPrimitives.WriteUInt16BigEndian(outputBuffer, _temperatureRegister);
                }
            }
        }
    }
}
