// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections.Generic;
using System.Device.I2c;
using System.Threading.Tasks;
using UnitsNet;
using Xunit;

namespace Iot.Device.Scd4x.Tests
{
    public sealed class Scd4xTests
    {
        [Theory]
        [InlineData(1013, 0x03, 0xF5, 0xDB)]
        [InlineData(1013.5, 0x03, 0xF6, 0x88)]
        [InlineData(1013.9, 0x03, 0xF6, 0x88)]
        [InlineData(699, 0x02, 0xBC, 0x9A)]
        [InlineData(1201, 0x04, 0xB0, 0xBD)]
        public void SetPressureCalibrationWritesAmbientPressure(double hectopascals, byte high, byte low, byte crc)
        {
            SimulatedScd4x device = new();
            using Scd4x sensor = new(device);
            device.Writes.Clear();

            sensor.SetPressureCalibration(Pressure.FromHectopascals(hectopascals));

            Assert.Equal(new byte[] { 0xE0, 0x00, high, low, crc }, Assert.Single(device.Writes));
        }

        [Fact]
        public async Task SetPressureCalibrationAsyncWritesDatasheetExample()
        {
            SimulatedScd4x device = new();
            using Scd4x sensor = new(device);
            device.Writes.Clear();

            await sensor.SetPressureCalibrationAsync(Pressure.FromPascals(98_700));

            Assert.Equal(new byte[] { 0xE0, 0x00, 0x03, 0xDB, 0x42 }, Assert.Single(device.Writes));
        }

        private sealed class SimulatedScd4x : I2cSimulatedDeviceBase
        {
            public SimulatedScd4x()
                : base(new I2cConnectionSettings(1, Scd4x.DefaultI2cAddress))
            {
            }

            public List<byte[]> Writes { get; } = new();

            public override void WriteRead(byte[] inputBuffer, byte[] outputBuffer)
            {
                Writes.Add(inputBuffer);
            }
        }
    }
}
