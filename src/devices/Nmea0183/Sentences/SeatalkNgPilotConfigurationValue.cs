// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

#pragma warning disable CS1591
namespace Iot.Device.Nmea0183.Sentences
{
    public class SeatalkNgPilotConfigurationValue : Nmea2000PackedMessage
    {
        /// <summary>
        /// Hexadecimal identifier for this message
        /// </summary>
        public const int HexId = 0x1EF00;

        public ManufacturerCode Manufacturer
        {
            get;
        }

        public IndustryCode Industry
        {
            get;
        }

        /// <summary>
        /// Supported values:
        /// 108 (Pilot configuration)
        /// </summary>
        public uint ProprietaryId
        {
            get;
        }

        /// <summary>
        /// Supported values:
        /// 38 Auto Turn, boolean
        /// </summary>
        public uint Command
        {
            get;
        }

        public object? Value
        {
            get;
            init;
        }

        public override uint Identifier => HexId;

        public override string ToReadableContent()
        {
            return $"SeatalkNg Proprietary stuff: {ProprietaryId} {Command} {Value}";
        }

        public SeatalkNgPilotConfigurationValue(bool value, byte destinationAddress)
        {
            Manufacturer = ManufacturerCode.Raymarine;
            Industry = IndustryCode.Marine;
            ProprietaryId = 108;
            Command = 38;
            Value = value;
            DestinationAddress = destinationAddress;
            Valid = true;
        }

        /// <summary>
        /// Create a message object from a sentence
        /// </summary>
        /// <param name="sentence">The sentence</param>
        /// <param name="time">The current time</param>
        public SeatalkNgPilotConfigurationValue(TalkerSentence sentence, DateTimeOffset time)
            : this(sentence.TalkerId, Matches(sentence) ? sentence.Fields : throw new ArgumentException($"SentenceId does not match expected id '{Id}'"), time)
        {
        }

        /// <summary>
        /// Creates a message object from a decoded sentence
        /// </summary>
        /// <param name="talkerId">The source talker id</param>
        /// <param name="fields">The parameters</param>
        /// <param name="time">The current time</param>
        private SeatalkNgPilotConfigurationValue(TalkerId talkerId, IEnumerable<string> fields, DateTimeOffset time)
            : base(talkerId, Id, time)
        {
            Manufacturer = ManufacturerCode.Raymarine;
            Industry = IndustryCode.Marine;

            IEnumerator<string> field = fields.GetEnumerator();

            ParseCommonFields(field, true);

            string data = ReadString(field);

            if (ReadManufacturerAndIndustryFromHexString(data, 0, out ManufacturerCode manf, out IndustryCode ind))
            {
                Manufacturer = manf;
                Industry = ind;
            }

            if (ReadByteFromHexString(data, 4, out byte proprietaryId))
            {
                ProprietaryId = proprietaryId;
            }
            else
            {
                ProprietaryId = 0;
            }

            if (ReadByteFromHexString(data, 6, out byte command))
            {
                Command = command;
            }
            else
            {
                Command = 0;
            }

            if (ProprietaryId != 108 || Command != 38 || Manufacturer != ManufacturerCode.Raymarine || Industry != IndustryCode.Marine)
            {
                // Not the message we expect
                // Throwing an exception here could be very expensive if we are scanning for a specific message, so just mark it as invalid and use this
                // flag to indicate that we don't know how to decode it. The caller can then check the other fields to see if they match what they are looking for.
                Valid = false;
                return;
            }

            if (ReadByteFromHexString(data, 8, out byte value1) && ReadByteFromHexString(data, 10, out byte value2))
            {
                if (value1 == 0 && value2 == 1)
                {
                    Value = true;
                }
                else if (value1 == 0 && value2 == 0)
                {
                    Value = false;
                }
            }

            // Can't currently read the value
            Valid = true;
        }

        /// <inheritdoc/>
        public override bool ReplacesOlderInstance => false;

        public override string ToNmeaParameterList()
        {
            string manufacturer = WriteManufacturerAndIndustryToHex(Manufacturer, Industry);

            string data = ProprietaryId.ToString("X2", CultureInfo.InvariantCulture);
            data += Command.ToString("X2", CultureInfo.InvariantCulture);
            if (Value is bool b)
            {
                data += "00" + (b ? "01" : "00") + "000000";
            }
            else
            {
                // Don't know how to report these
                data += "0000000000";
            }

            return base.ToNmeaParameterList() + manufacturer + data;
        }
    }
}
