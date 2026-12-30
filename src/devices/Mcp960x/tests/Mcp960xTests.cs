// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Buffers.Binary;
using System.Device.I2c;
using Xunit;

namespace Iot.Device.Mcp960x.Tests
{
    public sealed class Mcp960xTests
    {
        // MCP960X datasheet, register 5-2 and equation 5-1
        [Theory]
        [InlineData(0x55C0, 1372)]
        [InlineData(0x064F, 100.9375)]
        [InlineData(0x0190, 25)]
        [InlineData(0x0001, 0.0625)]
        [InlineData(0x0000, 0)]
        [InlineData(0xFFFF, -0.0625)]
        [InlineData(0xFFF0, -1)]
        [InlineData(0xFF60, -10)]
        [InlineData(0xF380, -200)]
        public void GetTemperatureReadsSignedValue(ushort register, double expectedDegreesCelsius)
        {
            using Mcp960x sensor = new(new SimulatedMcp960x(0x00, register));

            Assert.Equal(expectedDegreesCelsius, sensor.GetTemperature().DegreesCelsius);
        }

        // MCP960X datasheet, register 5-3 and equation 5-2
        [Theory]
        [InlineData(0x55C0, 1372)]
        [InlineData(0x0190, 25)]
        [InlineData(0x0000, 0)]
        [InlineData(0xFFFF, -0.0625)]
        [InlineData(0xFE20, -30)]
        [InlineData(0xF380, -200)]
        public void GetHotJunctionTemperatureReadsSignedValue(ushort register, double expectedDegreesCelsius)
        {
            using Mcp960x sensor = new(new SimulatedMcp960x(0x01, register));

            Assert.Equal(expectedDegreesCelsius, sensor.GetHotJunctionTemperature().DegreesCelsius);
        }

        // MCP960X datasheet, register 5-4 and equation 5-3
        [Theory]
        [InlineData(0x07D0, 125)]
        [InlineData(0x0190, 25)]
        [InlineData(0x0004, 0.25)]
        [InlineData(0x0000, 0)]
        [InlineData(0xFFFF, -0.0625)]
        [InlineData(0xFFFC, -0.25)]
        [InlineData(0xFF60, -10)]
        [InlineData(0xFD80, -40)]
        public void GetColdJunctionTemperatureReadsSignedValue(ushort register, double expectedDegreesCelsius)
        {
            using Mcp960x sensor = new(new SimulatedMcp960x(0x02, register));

            Assert.Equal(expectedDegreesCelsius, sensor.GetColdJunctionTemperature().DegreesCelsius);
        }

        private sealed class SimulatedMcp960x : I2cSimulatedDeviceBase
        {
            private readonly byte _temperatureRegister;
            private readonly ushort _temperature;
            private byte _selectedRegister;

            public SimulatedMcp960x(byte temperatureRegister, ushort temperature)
                : base(new I2cConnectionSettings(1, 0x67))
            {
                _temperatureRegister = temperatureRegister;
                _temperature = temperature;
            }

            public override void WriteRead(byte[] inputBuffer, byte[] outputBuffer)
            {
                if (inputBuffer.Length > 0)
                {
                    _selectedRegister = inputBuffer[0];
                }

                if (outputBuffer.Length > 0)
                {
                    Assert.Equal(_temperatureRegister, _selectedRegister);
                    BinaryPrimitives.WriteUInt16BigEndian(outputBuffer, _temperature);
                }
            }
        }
    }
}
