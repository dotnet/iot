// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System;
using System.Buffers.Binary;
using System.Device.I2c;

namespace Am2320.Tests
{
    internal class SimulatedAm2320 : I2cSimulatedDeviceBase
    {
        private readonly ushort _humidity;
        private readonly ushort _temperature;

        public SimulatedAm2320(I2cConnectionSettings settings, ushort humidity, ushort temperature)
            : base(settings)
        {
            _humidity = humidity;
            _temperature = temperature;
        }

        public override void WriteRead(byte[] inputBuffer, byte[] outputBuffer)
        {
            // The answer to a read of the 4 registers 0x00-0x03: function code, length, humidity, temperature and CRC
            if (outputBuffer.Length == 8)
            {
                outputBuffer[0] = 0x03;
                outputBuffer[1] = 0x04;
                BinaryPrimitives.WriteUInt16BigEndian(outputBuffer.AsSpan(2), _humidity);
                BinaryPrimitives.WriteUInt16BigEndian(outputBuffer.AsSpan(4), _temperature);
                BinaryPrimitives.WriteUInt16LittleEndian(outputBuffer.AsSpan(6), Crc16(outputBuffer.AsSpan(0, 6)));
            }
        }

        private static ushort Crc16(ReadOnlySpan<byte> data)
        {
            ushort crc = 0xFFFF;
            foreach (byte value in data)
            {
                crc ^= value;
                for (int i = 0; i < 8; i++)
                {
                    crc = (ushort)((crc & 1) != 0 ? (crc >> 1) ^ 0xA001 : crc >> 1);
                }
            }

            return crc;
        }
    }
}
