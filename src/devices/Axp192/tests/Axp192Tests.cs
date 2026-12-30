// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System;
using System.Buffers.Binary;
using System.Device.I2c;
using Xunit;

namespace Iot.Device.Axp192.Tests
{
    public sealed class Axp192Tests
    {
        // AXP192 datasheet, registers 0x70 to 0x72:
        // Pbat = register value * voltage LSB (1.1 mV) * current LSB (0.5 mA) / 1000, in mW
        [Theory]
        [InlineData(0x000000, 0)]
        [InlineData(0x000001, 0.00055)]
        [InlineData(0x00FFFF, 36.04425)]
        [InlineData(0x010000, 36.0448)]
        [InlineData(0x163140, 799.92)] // 3636 * 1.1 mV and 400 * 0.5 mA
        [InlineData(0xFFFFFF, 9227.46825)]
        public void GetBatteryInstantaneousPowerReadsAllBytesAndAppliesScale(int register, double expectedMilliwatts)
        {
            SimulatedAxp192 device = new();
            device.Registers[0x70] = (byte)(register >> 16);
            device.Registers[0x71] = (byte)(register >> 8);
            device.Registers[0x72] = (byte)register;
            using Axp192 power = new(device);

            Assert.Equal(expectedMilliwatts, (double)power.GetBatteryInstantaneousPower().Milliwatts, 6);
        }

        // AXP192 datasheet, registers 0xB0 to 0xB7:
        // C = 65536 * current LSB (0.5 mA) * (charge - discharge) / 3600 / ADC rate, in mAh
        [Theory]
        [InlineData(0x00000000, 0x00000000, 0xC0, 200)]
        [InlineData(0x00000100, 0x00000000, 0xC0, 200)]
        [InlineData(0x00000001, 0x00000000, 0xC0, 200)]
        [InlineData(0x000000FF, 0x00000000, 0x00, 25)]
        [InlineData(0x00000000, 0x000000FF, 0x40, 50)]
        [InlineData(0x00001234, 0x00001256, 0x80, 100)]
        [InlineData(0x12345678, 0x00000000, 0xC0, 200)]
        [InlineData(0x00000000, 0x12345678, 0xC0, 200)]
        public void GetCoulombReadsAllBytes(uint charge, uint discharge, byte adcRegister, int adcRate)
        {
            SimulatedAxp192 device = new();
            BinaryPrimitives.WriteUInt32BigEndian(device.Registers.AsSpan(0xB0), charge);
            BinaryPrimitives.WriteUInt32BigEndian(device.Registers.AsSpan(0xB4), discharge);
            device.Registers[0x84] = adcRegister;
            using Axp192 power = new(device);

            double expectedMilliampereHours = 65536 * 0.5 * ((double)charge - discharge) / 3600 / adcRate;

            // 1 mAh is 3.6 As
            Assert.Equal(expectedMilliampereHours * 3.6, power.GetCoulomb().AmperesPerSecond, 6);
        }

        private sealed class SimulatedAxp192 : I2cSimulatedDeviceBase
        {
            public SimulatedAxp192()
                : base(new I2cConnectionSettings(1, Axp192.I2cDefaultAddress))
            {
            }

            public byte[] Registers { get; } = new byte[256];

            public override void WriteRead(byte[] inputBuffer, byte[] outputBuffer)
            {
                if (inputBuffer.Length > 0)
                {
                    CurrentRegister = inputBuffer[0];
                }

                Registers.AsSpan(CurrentRegister, outputBuffer.Length).CopyTo(outputBuffer);
            }
        }
    }
}
