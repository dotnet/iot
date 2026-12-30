// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System;
using System.Device.Gpio;

namespace Iot.Device.Button
{
    /// <summary>
    /// GPIO implementation of Button.
    /// Inherits from ButtonBase.
    /// </summary>
    /// <remarks>
    /// The button starts to listen to the pin when the first event handler is added, so pin changes before that raise no events.
    /// Until then <see cref="ButtonBase.IsPressed"/> reads the pin level. A button that is already held down at that moment
    /// is reported as pressed, and no events are raised for this initial state.
    /// </remarks>
    public class GpioButton : ButtonBase
    {
        private readonly object _subscriptionLock = new object();
        private readonly object _stateLock = new object();

        private GpioController _gpioController;
        private PinMode _gpioPinMode;
        private PinMode _eventPinMode;

        private int _buttonPin;
        private bool _shouldDispose;

        private volatile bool _subscribed = false;
        private volatile bool _stateKnown = false;
        private bool _disposed = false;

        /// <summary>
        /// Specify whether the Gpio associated with the button has an external resistor acting as pull-up or pull-down.
        /// </summary>
        public bool HasExternalResistor { get; private set; } = false;

        /// <summary>
        /// Initialization of the button.
        /// </summary>
        /// <param name="buttonPin">GPIO pin of the button.</param>
        /// <param name="isPullUp">True if the Gpio is either pulled up in hardware or in the Gpio configuration (see <paramref name="hasExternalResistor"/>. False if instead the Gpio is pulled down.</param>
        /// <param name="hasExternalResistor">When False the pull resistor is configured using the Gpio PinMode.InputPullUp or PinMode.InputPullDown (if supported by the board). Otherwise the Gpio is configured as PinMode.Input.</param>
        /// <param name="gpio">Gpio Controller.</param>
        /// <param name="shouldDispose">True to dispose the GpioController.</param>
        /// <param name="debounceTime">The amount of time during which the transitions are ignored, or zero</param>
        public GpioButton(int buttonPin, bool isPullUp = true, bool hasExternalResistor = false,
            GpioController? gpio = null, bool shouldDispose = true, TimeSpan debounceTime = default)
            : this(buttonPin, DefaultDoublePressTime, DefaultHoldingTime, isPullUp, hasExternalResistor, gpio, shouldDispose, debounceTime)
        {
        }

        /// <summary>
        /// Initialization of the button.
        /// </summary>
        /// <param name="buttonPin">GPIO pin of the button.</param>
        /// <param name="doublePress">Max ticks between button presses to count as doublepress.</param>
        /// <param name="holding">Min ms a button is pressed to count as holding.</param>
        /// <param name="isPullUp">True if the Gpio is either pulled up in hardware or in the Gpio configuration (see <paramref name="hasExternalResistor"/>. False if instead the Gpio is pulled down.</param>
        /// <param name="hasExternalResistor">When False the pull resistor is configured using the Gpio PinMode.InputPullUp or PinMode.InputPullDown (if supported by the board). Otherwise the Gpio is configured as PinMode.Input.</param>
        /// <param name="gpio">Gpio Controller.</param>
        /// <param name="shouldDispose">True to dispose the GpioController.</param>
        /// <param name="debounceTime">The amount of time during which the transitions are ignored, or zero</param>
        public GpioButton(int buttonPin,
            TimeSpan doublePress,
            TimeSpan holding,
            bool isPullUp = true,
            bool hasExternalResistor = false,
            GpioController? gpio = null,
            bool shouldDispose = true,
            TimeSpan debounceTime = default)
            : base(doublePress, holding, debounceTime)
        {
            _gpioController = gpio ?? new GpioController();
            _shouldDispose = gpio == null ? true : shouldDispose;
            _buttonPin = buttonPin;
            HasExternalResistor = hasExternalResistor;

            _eventPinMode = isPullUp ? PinMode.InputPullUp : PinMode.InputPullDown;
            _gpioPinMode = hasExternalResistor
                ? _gpioPinMode = PinMode.Input
                : _gpioPinMode = _eventPinMode;

            if (!_gpioController.IsPinModeSupported(_buttonPin, _gpioPinMode))
            {
                if (_gpioPinMode == PinMode.Input)
                {
                    throw new ArgumentException($"The pin {_buttonPin} cannot be configured as Input");
                }

                throw new ArgumentException($"The pin {_buttonPin} cannot be configured as {(isPullUp ? "pull-up" : "pull-down")}. Use an external resistor and set {nameof(HasExternalResistor)}=true");
            }

            try
            {
                _gpioController.OpenPin(_buttonPin, _gpioPinMode);
            }
            catch (Exception)
            {
                if (shouldDispose)
                {
                    _gpioController.Dispose();
                }

                throw;
            }
        }

        /// <summary>
        /// Subscribes to the pin when the first event handler is added. The subscription is removed in <see cref="Dispose(bool)"/>.
        /// </summary>
        private protected override void OnHandlerAdding()
        {
            lock (_subscriptionLock)
            {
                if ((_subscribed && _stateKnown) || _disposed)
                {
                    return;
                }

                if (!_subscribed)
                {
                    _gpioController.RegisterCallbackForPinValueChangedEvent(
                        _buttonPin,
                        PinEventTypes.Falling | PinEventTypes.Rising,
                        PinStateChanged);
                    _subscribed = true;
                }

                // A button already held down produces no edge, so take the initial state from the pin level.
                // This only sets the state; no events are raised.
                bool isPressed = IsPinAtPressedLevel();
                lock (_stateLock)
                {
                    // An edge that was reported in the meantime has already set the state.
                    if (!_stateKnown)
                    {
                        IsPressed = isPressed;
                        _stateKnown = true;
                    }
                }
            }
        }

        /// <inheritdoc/>
        private protected override bool GetIsPressed() => _stateKnown || _disposed ? base.GetIsPressed() : IsPinAtPressedLevel();

        private bool IsPinAtPressedLevel()
        {
            PinValue value = _gpioController.Read(_buttonPin);
            return _eventPinMode == PinMode.InputPullUp ? value == PinValue.Low : value == PinValue.High;
        }

        /// <summary>
        /// Handles changes in GPIO pin, based on whether the system is pullup or pulldown.
        /// </summary>
        /// <param name="sender">The sender object.</param>
        /// <param name="pinValueChangedEventArgs">The pin argument changes.</param>
        private void PinStateChanged(object sender, PinValueChangedEventArgs pinValueChangedEventArgs)
        {
            lock (_stateLock)
            {
                _stateKnown = true;
            }

            switch (pinValueChangedEventArgs.ChangeType)
            {
                case PinEventTypes.Falling:
                    if (_eventPinMode == PinMode.InputPullUp)
                    {
                        HandleButtonPressed();
                    }
                    else
                    {
                        HandleButtonReleased();
                    }

                    break;
                case PinEventTypes.Rising:
                    if (_eventPinMode == PinMode.InputPullUp)
                    {
                        HandleButtonReleased();
                    }
                    else
                    {
                        HandleButtonPressed();
                    }

                    break;
            }
        }

        /// <summary>
        /// Internal cleanup.
        /// </summary>
        /// <param name="disposing">Disposing.</param>
        protected override void Dispose(bool disposing)
        {
            if (_disposed)
            {
                return;
            }

            if (disposing)
            {
                if (_subscribed)
                {
                    _gpioController.UnregisterCallbackForPinValueChangedEvent(_buttonPin, PinStateChanged);
                }

                if (_shouldDispose)
                {
                    _gpioController?.Dispose();
                }
                else
                {
                    _gpioController.ClosePin(_buttonPin);
                }

                _gpioController = null!;
            }

            base.Dispose(disposing);
            _disposed = true;
        }
    }
}
