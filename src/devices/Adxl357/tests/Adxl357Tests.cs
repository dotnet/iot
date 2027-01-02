// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System;
using System.Device.I2c;
using System.Numerics;
using System.Threading.Tasks;
using Xunit;

namespace Iot.Device.Adxl357.Tests
{
    public sealed class Adxl357Tests
    {
        // ADXL356/ADXL357 datasheet Rev. A, page 28: "The acceleration data is twos complement, 20-bit data."
        [Theory]
        [InlineData(0x7FFFF, 524287)]
        [InlineData(0x0C800, 51200)]
        [InlineData(0x00001, 1)]
        [InlineData(0x00000, 0)]
        [InlineData(0xFFFFF, -1)]
        [InlineData(0xF3800, -51200)]
        [InlineData(0x80001, -524287)]
        [InlineData(0x80000, -524288)]
        public void AccelerationReadsSignedValue(int data, float expected)
        {
            using Adxl357 x = new(new SimulatedAdxl357(data, 0, 0));
            using Adxl357 y = new(new SimulatedAdxl357(0, data, 0));
            using Adxl357 z = new(new SimulatedAdxl357(0, 0, data));

            Assert.Equal(new Vector3(expected, 0, 0), x.Acceleration);
            Assert.Equal(new Vector3(0, expected, 0), y.Acceleration);
            Assert.Equal(new Vector3(0, 0, expected), z.Acceleration);
        }

        // ADXL356/ADXL357 datasheet Rev. A, table 2: 51,200 LSB/g in the ±10 g range
        [Fact]
        public async Task CalibratedAccelerationIsInG()
        {
            // The sensor is horizontal: X = -0.01 g, Y = 0.01 g, Z = 1 g
            using Adxl357 sensor = new(new SimulatedAdxl357(0xFFE00, 0x00200, 0x0C800));

            await sensor.CalibrateAccelerationSensor(1, TimeSpan.Zero);
            Vector3 acceleration = sensor.Acceleration;

            Assert.Equal(-0.01, acceleration.X, 5);
            Assert.Equal(0.01, acceleration.Y, 5);
            Assert.Equal(1, acceleration.Z, 5);
        }

        private sealed class SimulatedAdxl357 : I2cSimulatedDeviceBase
        {
            private readonly int[] _axes;
            private byte _selectedRegister;

            public SimulatedAdxl357(int x, int y, int z)
                : base(new I2cConnectionSettings(1, Adxl357.DefaultI2CAddress))
            {
                _axes = new[] { x, y, z };
            }

            public override void WriteRead(byte[] inputBuffer, byte[] outputBuffer)
            {
                if (inputBuffer.Length > 0)
                {
                    _selectedRegister = inputBuffer[0];
                }

                if (outputBuffer.Length == 0)
                {
                    return;
                }

                switch (_selectedRegister)
                {
                    case 0x04: // Status: DATA_RDY
                        outputBuffer[0] = 0x01;
                        break;
                    case 0x11: // FIFO_DATA: 20 bits for each axis, left justified
                        Assert.Equal(9, outputBuffer.Length);
                        for (int i = 0; i < _axes.Length; i++)
                        {
                            outputBuffer[3 * i] = (byte)(_axes[i] >> 12);
                            outputBuffer[3 * i + 1] = (byte)(_axes[i] >> 4);
                            outputBuffer[3 * i + 2] = (byte)(_axes[i] << 4);
                        }

                        outputBuffer[2] |= 0x01; // X-axis marker
                        break;
                    case 0x2C: // Range: reset value
                        outputBuffer[0] = 0x81;
                        break;
                    default:
                        throw new InvalidOperationException($"Unexpected read of register 0x{_selectedRegister:X2}");
                }
            }
        }
    }
}
