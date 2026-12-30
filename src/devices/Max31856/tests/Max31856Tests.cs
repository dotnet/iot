// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System;
using System.Device.Spi;
using Xunit;

namespace Iot.Device.Max31856.Tests
{
    public sealed class Max31856Tests
    {
        // MAX31856 datasheet, table 3
        [Theory]
        [InlineData(0x64, 0x00, 0x00, 1600)]
        [InlineData(0x3E, 0x80, 0x00, 1000)]
        [InlineData(0x06, 0x4F, 0x00, 100.9375)]
        [InlineData(0x01, 0x90, 0x00, 25)]
        [InlineData(0x00, 0x01, 0x00, 0.0625)]
        [InlineData(0x00, 0x00, 0x00, 0)]
        [InlineData(0xFF, 0xFF, 0x00, -0.0625)]
        [InlineData(0xFF, 0xFC, 0x00, -0.25)]
        [InlineData(0xFF, 0xF0, 0x00, -1)]
        [InlineData(0xF0, 0x60, 0x00, -250)]
        public void GetTemperatureReadsSignedValue(byte high, byte middle, byte low, double expectedDegreesCelsius)
        {
            SimulatedMax31856 device = new();
            device.Registers[0x0C] = high;
            device.Registers[0x0D] = middle;
            device.Registers[0x0E] = low;
            using Max31856 sensor = new(device);

            Assert.Equal(expectedDegreesCelsius, sensor.GetTemperature().DegreesCelsius);
        }

        // MAX31856 datasheet, table 2
        [Theory]
        [InlineData(0x7F, 0xFC, 127.984375)]
        [InlineData(0x7F, 0x00, 127)]
        [InlineData(0x7D, 0x00, 125)]
        [InlineData(0x40, 0x00, 64)]
        [InlineData(0x19, 0x00, 25)]
        [InlineData(0x00, 0x80, 0.5)]
        [InlineData(0x00, 0x04, 0.015625)]
        [InlineData(0x00, 0x00, 0)]
        [InlineData(0xFF, 0x80, -0.5)]
        [InlineData(0xE7, 0x00, -25)]
        [InlineData(0xC9, 0x00, -55)]
        public void GetColdJunctionTemperatureReadsSignedValue(byte high, byte low, double expectedDegreesCelsius)
        {
            SimulatedMax31856 device = new();
            device.Registers[0x0A] = high;
            device.Registers[0x0B] = low;
            using Max31856 sensor = new(device);

            Assert.Equal(expectedDegreesCelsius, sensor.GetColdJunctionTemperature().DegreesCelsius);
        }

        private sealed class SimulatedMax31856 : SpiDevice
        {
            public byte[] Registers { get; } = new byte[16];

            public override SpiConnectionSettings ConnectionSettings { get; } = new(0, 0);

            public override void Read(Span<byte> buffer) => throw new NotSupportedException();

            public override void Write(ReadOnlySpan<byte> buffer)
            {
                // The write address of a register is its read address + 0x80
                buffer.Slice(1).CopyTo(Registers.AsSpan(buffer[0] - 0x80));
            }

            public override void TransferFullDuplex(ReadOnlySpan<byte> writeBuffer, Span<byte> readBuffer)
            {
                Assert.Equal(writeBuffer.Length, readBuffer.Length);
                Registers.AsSpan(writeBuffer[0], readBuffer.Length - 1).CopyTo(readBuffer.Slice(1));
            }
        }
    }
}
