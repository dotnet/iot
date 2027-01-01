// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System;
using System.Device.Gpio;
using System.Device.Gpio.Tests;
using System.IO;
using System.Reflection;

using Moq;
using Xunit;

namespace Iot.Device.Button.Tests
{
    public class GpioButtonTests
    {
        private const int ButtonPin = 12;

        private readonly Mock<MockableGpioDriver> _driver;

        public GpioButtonTests()
        {
            _driver = new Mock<MockableGpioDriver>();
            _driver.CallBase = true;
            _driver.Setup(x => x.IsPinModeSupportedEx(ButtonPin, It.IsAny<PinMode>())).Returns(true);
        }

        [Fact]
        public void If_Button_Is_Created_And_Disposed_Pin_Is_Opened_And_Closed()
        {
            GpioButton button = CreateButton(PinValue.High);

            _driver.Verify(x => x.OpenPinEx(ButtonPin), Times.Once);
            _driver.Verify(x => x.SetPinModeEx(ButtonPin, PinMode.InputPullUp), Times.Once);

            button.Dispose();

            VerifySubscriptions(Times.Never());
            _driver.Verify(x => x.RemoveCallbackForPinValueChangedEventEx(ButtonPin, It.IsAny<PinChangeEventHandler>()), Times.Never);
            _driver.Verify(x => x.ClosePinEx(ButtonPin), Times.Once);
        }

        [Theory]
        [InlineData(nameof(GpioButton.ButtonDown))]
        [InlineData(nameof(GpioButton.ButtonUp))]
        [InlineData(nameof(GpioButton.Press))]
        [InlineData(nameof(GpioButton.DoublePress))]
        [InlineData(nameof(GpioButton.Holding))]
        public void If_First_Handler_Is_Added_Pin_Is_Subscribed_Once_Until_Dispose(string eventName)
        {
            EventHandler<EventArgs> handler = (sender, e) => { };
            EventHandler<ButtonHoldingEventArgs> holdingHandler = (sender, e) => { };
            EventInfo buttonEvent = typeof(GpioButton).GetEvent(eventName)!;
            Delegate eventHandler = eventName == nameof(GpioButton.Holding) ? holdingHandler : handler;

            GpioButton button = CreateButton(PinValue.High);
            VerifySubscriptions(Times.Never());

            buttonEvent.AddEventHandler(button, eventHandler);
            VerifySubscriptions(Times.Once());

            buttonEvent.AddEventHandler(button, eventHandler);
            buttonEvent.RemoveEventHandler(button, eventHandler);
            buttonEvent.RemoveEventHandler(button, eventHandler);
            buttonEvent.AddEventHandler(button, eventHandler);
            VerifySubscriptions(Times.Once());
            _driver.Verify(x => x.RemoveCallbackForPinValueChangedEventEx(ButtonPin, It.IsAny<PinChangeEventHandler>()), Times.Never);

            button.Dispose();
            _driver.Verify(x => x.RemoveCallbackForPinValueChangedEventEx(ButtonPin, It.IsAny<PinChangeEventHandler>()), Times.Once);
        }

        [Fact]
        public void If_Pin_Changes_Before_First_Handler_Is_Added_Press_Is_Not_Raised()
        {
            PinChangeEventHandler? subscription = null;
            _driver.Setup(x => x.AddCallbackForPinValueChangedEventEx(ButtonPin, It.IsAny<PinEventTypes>(), It.IsAny<PinChangeEventHandler>()))
                .Callback((int pin, PinEventTypes eventTypes, PinChangeEventHandler callback) => subscription = callback);
            int presses = 0;

            using GpioButton button = CreateButton(PinValue.High);

            // The pin changes here, but a driver reports it from its own thread, which can be after the handler is added.
            PinChangeEventHandler? subscriptionAtPinChange = subscription;
            button.Press += (sender, e) => presses++;
            subscriptionAtPinChange?.Invoke(this, new PinValueChangedEventArgs(PinEventTypes.Falling, ButtonPin));
            subscriptionAtPinChange?.Invoke(this, new PinValueChangedEventArgs(PinEventTypes.Rising, ButtonPin));
            Assert.Equal(0, presses);

            ChangePin(PinValue.Low);
            ChangePin(PinValue.High);
            Assert.Equal(1, presses);
        }

        [Fact]
        public void If_Pin_Changes_Before_First_Handler_Is_Added_Next_Press_Is_Not_A_DoublePress()
        {
            int doublePresses = 0;

            using GpioButton button = CreateButton(PinValue.High);
            button.IsDoublePressEnabled = true;
            ChangePin(PinValue.Low);
            ChangePin(PinValue.High);
            button.DoublePress += (sender, e) => doublePresses++;

            ChangePin(PinValue.Low);
            ChangePin(PinValue.High);
            Assert.Equal(0, doublePresses);

            ChangePin(PinValue.Low);
            ChangePin(PinValue.High);
            Assert.Equal(1, doublePresses);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void If_No_Handler_Is_Added_IsPressed_Follows_Pin_Level(bool isPullUp)
        {
            PinValue released = isPullUp ? PinValue.High : PinValue.Low;
            using GpioButton button = CreateButton(released, isPullUp);

            ChangePin(!released);
            Assert.True(button.IsPressed);

            ChangePin(released);
            Assert.False(button.IsPressed);
        }

        [Fact]
        public void If_Button_Is_Held_When_First_Handler_Is_Added_IsPressed_Is_Kept_Until_Release()
        {
            int buttonDowns = 0;
            int buttonUps = 0;

            using GpioButton button = CreateButton(PinValue.High);
            ChangePin(PinValue.Low);
            button.ButtonDown += (sender, e) => buttonDowns++;
            button.ButtonUp += (sender, e) => buttonUps++;
            Assert.True(button.IsPressed);

            ChangePin(PinValue.High);
            Assert.False(button.IsPressed);
            Assert.Equal(0, buttonDowns);
            Assert.Equal(1, buttonUps);
        }

        [Fact]
        public void If_Button_Is_Disposed_Adding_A_Handler_Does_Not_Subscribe_To_Pin()
        {
            GpioButton button = CreateButton(PinValue.High);
            button.Dispose();

            button.Press += (sender, e) => { };

            VerifySubscriptions(Times.Never());
            Assert.False(button.IsPressed);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(100)]
        public void If_Button_Is_Released_While_Initial_State_Is_Read_IsPressed_Is_False(int debounceMilliseconds)
        {
            using GpioButton button = CreateButton(PinValue.Low, debounceTime: TimeSpan.FromMilliseconds(debounceMilliseconds));
            _driver.Setup(x => x.ReadEx(ButtonPin)).Returns(() =>
            {
                ChangePin(PinValue.High);
                return PinValue.Low;
            });

            button.Press += (sender, e) => { };

            Assert.False(button.IsPressed);
        }

        [Fact]
        public void If_Button_Is_Released_During_Subscription_Release_Is_Debounced()
        {
            int buttonDowns = 0;

            using GpioButton button = new(ButtonPin, TimeSpan.FromHours(3), TimeSpan.FromHours(1), gpio: new GpioController(_driver.Object), debounceTime: TimeSpan.FromHours(1));
            _driver.Setup(x => x.AddCallbackForPinValueChangedEventEx(ButtonPin, It.IsAny<PinEventTypes>(), It.IsAny<PinChangeEventHandler>()))
                .Callback(() =>
                {
                    ChangePin(PinValue.Low);
                    ChangePin(PinValue.High);
                });

            button.ButtonDown += (sender, e) => buttonDowns++;

            // The release started the debounce time, so this press is ignored.
            ChangePin(PinValue.Low);
            Assert.Equal(0, buttonDowns);
        }

        [Fact]
        public void If_Initial_Read_Fails_Next_Handler_Reads_Again_Without_Second_Subscription()
        {
            using GpioButton button = CreateButton(PinValue.Low);
            _driver.Setup(x => x.ReadEx(ButtonPin)).Throws<IOException>();
            Assert.Throws<IOException>(() => button.Press += (sender, e) => { });

            _driver.Setup(x => x.ReadEx(ButtonPin)).Returns(PinValue.Low);
            button.Press += (sender, e) => { };

            Assert.True(button.IsPressed);
            VerifySubscriptions(Times.Once());
        }

        [Fact]
        public void If_Initial_Read_Fails_Dispose_Removes_Subscription()
        {
            GpioButton button = CreateButton(PinValue.Low);
            _driver.Setup(x => x.ReadEx(ButtonPin)).Throws<IOException>();
            Assert.Throws<IOException>(() => button.Press += (sender, e) => { });

            button.Dispose();

            _driver.Verify(x => x.RemoveCallbackForPinValueChangedEventEx(ButtonPin, It.IsAny<PinChangeEventHandler>()), Times.Once);
        }

        [Theory]
        [InlineData(true, 0, true)] // pull-up: pressed pulls the pin Low
        [InlineData(true, 1, false)]
        [InlineData(false, 1, true)] // pull-down: pressed pulls the pin High
        [InlineData(false, 0, false)]
        public void If_Button_Is_Created_IsPressed_Reflects_Pin_Level(bool isPullUp, int levelAtStartup, bool expectedIsPressed)
        {
            using GpioButton button = CreateButton(levelAtStartup, isPullUp);

            Assert.Equal(expectedIsPressed, button.IsPressed);
        }

        [Fact]
        public void If_Button_Has_External_PullUp_And_Pin_Is_Low_At_Startup_Button_Is_Pressed()
        {
            using GpioButton button = CreateButton(PinValue.Low, isPullUp: true, hasExternalResistor: true);

            _driver.Verify(x => x.SetPinModeEx(ButtonPin, PinMode.Input), Times.Once);
            Assert.True(button.IsPressed);
        }

        [Fact]
        public void If_Button_Is_Held_At_Startup_With_Debouncing_Release_Raises_ButtonUp_And_Press()
        {
            bool buttonUp = false;
            bool pressed = false;

            using GpioButton button = CreateButton(PinValue.Low, debounceTime: TimeSpan.FromMilliseconds(100));
            button.ButtonUp += (sender, e) => buttonUp = true;
            button.Press += (sender, e) => pressed = true;

            _driver.Object.FireEventHandler(ButtonPin, PinEventTypes.Rising);

            Assert.True(buttonUp);
            Assert.True(pressed);
            Assert.False(button.IsPressed);
        }

        private void VerifySubscriptions(Times times)
        {
            _driver.Verify(x => x.AddCallbackForPinValueChangedEventEx(ButtonPin, PinEventTypes.Falling | PinEventTypes.Rising, It.IsAny<PinChangeEventHandler>()), times);
        }

        private void ChangePin(PinValue level)
        {
            _driver.Setup(x => x.ReadEx(ButtonPin)).Returns(level);
            _driver.Object.FireEventHandler(ButtonPin, level == PinValue.Low ? PinEventTypes.Falling : PinEventTypes.Rising);
        }

        private GpioButton CreateButton(PinValue levelAtStartup, bool isPullUp = true, bool hasExternalResistor = false, TimeSpan debounceTime = default)
        {
            _driver.Setup(x => x.ReadEx(ButtonPin)).Returns(levelAtStartup);
            return new GpioButton(ButtonPin, isPullUp, hasExternalResistor, new GpioController(_driver.Object), shouldDispose: true, debounceTime);
        }
    }
}
