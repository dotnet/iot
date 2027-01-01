// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System;
using System.Threading;

namespace Iot.Device.Button
{
    /// <summary>
    /// Base implementation of Button logic.
    /// Hardware independent. Inherit for specific hardware handling.
    /// </summary>
    public class ButtonBase : IDisposable
    {
        internal static readonly TimeSpan DefaultDoublePressTime = TimeSpan.FromTicks(15000000);
        internal static readonly TimeSpan DefaultHoldingTime = TimeSpan.FromMilliseconds(2000);

        private readonly TimeProvider _timeProvider;

        private bool _disposed = false;

        private TimeSpan _doublePressTime;
        private TimeSpan _holdingTime;
        private TimeSpan _debounceTime;
        private long? _debounceStartTimestamp;

        private ButtonHoldingState _holdingState = ButtonHoldingState.Completed;

        private long? _lastPressTimestamp;
        private ITimer? _holdingTimer;
        private bool _isPressed;

        private event EventHandler<EventArgs>? ButtonUpHandlers;
        private event EventHandler<EventArgs>? ButtonDownHandlers;
        private event EventHandler<EventArgs>? PressHandlers;
        private event EventHandler<EventArgs>? DoublePressHandlers;
        private event EventHandler<ButtonHoldingEventArgs>? HoldingHandlers;

        /// <summary>
        /// Delegate for button up event.
        /// </summary>
        public event EventHandler<EventArgs>? ButtonUp
        {
            add
            {
                OnHandlerAdding();
                ButtonUpHandlers += value;
            }
            remove => ButtonUpHandlers -= value;
        }

        /// <summary>
        /// Delegate for button down event.
        /// </summary>
        public event EventHandler<EventArgs>? ButtonDown
        {
            add
            {
                OnHandlerAdding();
                ButtonDownHandlers += value;
            }
            remove => ButtonDownHandlers -= value;
        }

        /// <summary>
        /// The button was pressed. Consistent with the behaviour of a mouse click,
        /// this event is raised when the button is released after being pressed. It is not
        /// raised if the button is held down for a time longer than the configured holding time (and <see cref="IsHoldingEnabled"/> is true).
        /// </summary>
        /// <remarks>Older versions raised the event even if the button was held.</remarks>
        public event EventHandler<EventArgs>? Press
        {
            add
            {
                OnHandlerAdding();
                PressHandlers += value;
            }
            remove => PressHandlers -= value;
        }

        /// <summary>
        /// Event for button double pressed event.
        /// </summary>
        public event EventHandler<EventArgs>? DoublePress
        {
            add
            {
                OnHandlerAdding();
                DoublePressHandlers += value;
            }
            remove => DoublePressHandlers -= value;
        }

        /// <summary>
        /// Event for button holding event. <see cref="IsHoldingEnabled"/> must be set to true for this event to be raised.
        /// </summary>
        public event EventHandler<ButtonHoldingEventArgs>? Holding
        {
            add
            {
                OnHandlerAdding();
                HoldingHandlers += value;
            }
            remove => HoldingHandlers -= value;
        }

        /// <summary>
        /// Define if holding event is enabled on this button. If so, the <see cref="Holding"/> event will be raised
        /// when the button is pressed for a time longer than the configured holding time.
        /// Note that the <see cref="Press" /> event will not be raised in case of a holding event.
        /// </summary>
        public bool IsHoldingEnabled { get; set; } = false;

        /// <summary>
        /// Define if double press event is enabled or disabled on the button.
        /// </summary>
        public bool IsDoublePressEnabled { get; set; } = false;

        /// <summary>
        /// Indicates if the button is currently pressed.
        /// </summary>
        public bool IsPressed
        {
            get => GetIsPressed();
            set => _isPressed = value;
        }

        /// <summary>
        /// Initialization of the button with a default double press time and holding time.
        /// </summary>
        public ButtonBase()
            : this(DefaultDoublePressTime, DefaultHoldingTime, default)
        {
        }

        /// <summary>
        /// Initialization of the button.
        /// </summary>
        /// <param name="doublePress">Max time between button presses to count as doublePress.</param>
        /// <param name="holdingTime">Min time a button is pressed to count as holding.</param>
        /// <param name="debounceTime">The amount of time during which the transitions are ignored, or zero</param>
        public ButtonBase(TimeSpan doublePress, TimeSpan holdingTime, TimeSpan debounceTime)
            : this(doublePress, holdingTime, debounceTime, TimeProvider.System)
        {
        }

        /// <summary>
        /// Initialization of the button with a time provider.
        /// </summary>
        /// <param name="doublePress">The maximum time between button presses to count as a double press.</param>
        /// <param name="holdingTime">The minimum time a button is pressed to count as holding.</param>
        /// <param name="debounceTime">The amount of time during which transitions are ignored, or zero.</param>
        /// <param name="timeProvider">The provider used to measure elapsed time and create holding timers.</param>
        public ButtonBase(TimeSpan doublePress, TimeSpan holdingTime, TimeSpan debounceTime, TimeProvider timeProvider)
        {
            ArgumentNullException.ThrowIfNull(timeProvider);

            if (debounceTime.TotalMilliseconds * 3 > doublePress.TotalMilliseconds)
            {
                throw new ArgumentException($"The parameter {nameof(doublePress)} should be at least three times {nameof(debounceTime)}");
            }

            _doublePressTime = doublePress;
            _holdingTime = holdingTime;
            _debounceTime = debounceTime;
            _timeProvider = timeProvider;
        }

        /// <summary>
        /// Called before a handler is added to any of the events.
        /// </summary>
        private protected virtual void OnHandlerAdding()
        {
        }

        /// <summary>
        /// Gets the value of <see cref="IsPressed"/>.
        /// </summary>
        private protected virtual bool GetIsPressed() => _isPressed;

        /// <summary>
        /// Handler for pressing the button.
        /// </summary>
        protected void HandleButtonPressed()
        {
            if (_debounceStartTimestamp.HasValue &&
                _timeProvider.GetElapsedTime(_debounceStartTimestamp.Value) < _debounceTime)
            {
                return;
            }

            IsPressed = true;

            ButtonDownHandlers?.Invoke(this, EventArgs.Empty);

            if (IsHoldingEnabled)
            {
                _holdingTimer = _timeProvider.CreateTimer(StartHoldingHandler, null, _holdingTime, Timeout.InfiniteTimeSpan);
            }
        }

        /// <summary>
        /// Handler for releasing the button.
        /// </summary>
        protected void HandleButtonReleased()
        {
            if (_debounceTime.Ticks > 0 && !IsPressed)
            {
                return;
            }

            _debounceStartTimestamp = _timeProvider.GetTimestamp();
            _holdingTimer?.Dispose();
            _holdingTimer = null;

            IsPressed = false;

            ButtonUpHandlers?.Invoke(this, EventArgs.Empty);

            if (IsHoldingEnabled && _holdingState == ButtonHoldingState.Started)
            {
                _holdingState = ButtonHoldingState.Completed;
                HoldingHandlers?.Invoke(this, new ButtonHoldingEventArgs { HoldingState = ButtonHoldingState.Completed });
            }
            else
            {
                PressHandlers?.Invoke(this, EventArgs.Empty);
            }

            if (IsDoublePressEnabled)
            {
                long now = _timeProvider.GetTimestamp();
                if (!_lastPressTimestamp.HasValue)
                {
                    _lastPressTimestamp = now;
                }
                else
                {
                    if (_timeProvider.GetElapsedTime(_lastPressTimestamp.Value, now) <= _doublePressTime)
                    {
                        DoublePressHandlers?.Invoke(this, EventArgs.Empty);
                    }

                    _lastPressTimestamp = null;
                }
            }
        }

        /// <summary>
        /// Handler for holding the button.
        /// </summary>
        private void StartHoldingHandler(object? state)
        {
            _holdingTimer?.Dispose();
            _holdingTimer = null;
            _holdingState = ButtonHoldingState.Started;

            HoldingHandlers?.Invoke(this, new ButtonHoldingEventArgs { HoldingState = ButtonHoldingState.Started });
        }

        /// <summary>
        /// Cleanup resources.
        /// </summary>
        /// <param name="disposing">Disposing.</param>
        protected virtual void Dispose(bool disposing)
        {
            if (_disposed)
            {
                return;
            }

            if (disposing)
            {
                _holdingTimer?.Dispose();
                _holdingTimer = null;
            }

            _disposed = true;
        }

        /// <summary>
        /// Public dispose method for IDisposable interface.
        /// </summary>
        public void Dispose()
        {
            Dispose(true);
        }
    }
}
