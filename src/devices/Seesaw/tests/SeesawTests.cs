// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System;
using System.Buffers.Binary;
using System.Device.I2c;
using Xunit;

namespace Iot.Device.Seesaw.Tests
{
    public sealed class SeesawTests
    {
        [Theory]
        [InlineData(0xFFD80000, -40.0F)]
        [InlineData(0xFFFF0000, -1.0F)]
        [InlineData(0xFFFFC000, -0.25F)]
        [InlineData(0x00000000, 0.0F)]
        [InlineData(0x00194000, 25.25F)]
        [InlineData(0x00550000, 85.0F)]
        public void GetTemperatureReadsSignedValue(uint temperatureRegister, float expectedDegreesCelsius)
        {
            using Seesaw seesaw = new(new SimulatedSeesaw(temperatureRegister));

            Assert.Equal(expectedDegreesCelsius, seesaw.GetTemperature());
        }

        private sealed class SimulatedSeesaw : I2cSimulatedDeviceBase
        {
            private readonly uint _temperatureRegister;
            private byte[] _request = Array.Empty<byte>();

            public SimulatedSeesaw(uint temperatureRegister)
                : base(new I2cConnectionSettings(1, 0x36))
            {
                _temperatureRegister = temperatureRegister;
            }

            public override void WriteRead(byte[] inputBuffer, byte[] outputBuffer)
            {
                if (inputBuffer.Length > 0)
                {
                    _request = inputBuffer;
                }

                if (outputBuffer.Length == 0)
                {
                    return;
                }

                Assert.Equal(2, _request.Length);
                Assert.Equal(0x00, _request[0]);

                switch (_request[1])
                {
                    case 0x01:
                        Assert.Single(outputBuffer);
                        outputBuffer[0] = 0x55;
                        break;
                    case 0x02:
                    case 0x03:
                        Assert.Equal(4, outputBuffer.Length);
                        break;
                    case 0x04:
                        Assert.Equal(4, outputBuffer.Length);
                        BinaryPrimitives.WriteUInt32BigEndian(outputBuffer, _temperatureRegister);
                        break;
                    default:
                        Assert.Fail($"Unexpected register 0x{_request[1]:X2}");
                        break;
                }
            }
        }
    }
}
