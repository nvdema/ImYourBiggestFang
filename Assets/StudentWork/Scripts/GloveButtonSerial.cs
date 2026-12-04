using System;
using System.IO.Ports;
using System.Threading;
using UnityEngine;

/// <summary>
/// Reads the glove's catch button from the Arduino over a serial (COM) port.
///
/// The Arduino sends "1" while the button is held and "0" while it is released,
/// many times per second. This script keeps the latest value so
/// GloveTrackingSensor can treat the button like SPACE.
///
/// Reading happens on a background thread so the game never freezes
/// while it waits for the next message.
///
/// Requires: Edit > Project Settings > Player > Other Settings >
/// Api Compatibility Level = .NET Framework.
/// </summary>
public class GloveButtonSerial : MonoBehaviour
{
    [Header("Serial Port")]

    // The Arduino's port. Check Arduino IDE > Tools > Port (example: COM3).
    public string portName = "COM3";

    // Must match Serial.begin() in the Arduino sketch.
    public int baudRate = 9600;

    [Header("Settings")]

    // If no message arrives for this long, the button counts as released.
    // This stops the glove from getting stuck "catching" if the cable is pulled.
    public float messageTimeout = 0.5f;

    // Prints connection messages to the Console.
    public bool showDebugLogs = true;

    // The open serial port.
    private SerialPort serialPort;

    // Background thread that reads the port.
    private Thread readThread;

    // True while the background thread should keep reading.
    private volatile bool keepReading;

    // The latest button state sent by the Arduino.
    private volatile bool latestPressed;

    // Set by the background thread whenever a message arrives.
    private volatile bool receivedMessage;

    // The last time (game time) a message arrived.
    private float lastMessageTime = -999f;

    // The button state other scripts read this frame.
    private bool isPressed;

    // Opens the serial port and starts reading.
    void OnEnable()
    {
        try
        {
            serialPort = new SerialPort(portName, baudRate);
            serialPort.ReadTimeout = 100;
            serialPort.DtrEnable = true;
            serialPort.Open();

            keepReading = true;
            readThread = new Thread(ReadLoop);
            readThread.IsBackground = true;
            readThread.Start();

            if (showDebugLogs)
            {
                Debug.Log("GloveButtonSerial: connected to " + portName + ".");
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning("GloveButtonSerial: could not open " + portName + ". " + e.Message, this);
            serialPort = null;
        }
    }

    // Updates the button state once per frame on the main thread.
    void Update()
    {
        if (receivedMessage)
        {
            receivedMessage = false;
            lastMessageTime = Time.time;
        }

        bool timedOut = (Time.time - lastMessageTime) > messageTimeout;
        isPressed = latestPressed && !timedOut;
    }

    // Stops reading and closes the port so it can be opened again after a restart.
    void OnDisable()
    {
        keepReading = false;

        if (readThread != null)
        {
            readThread.Join(200);
            readThread = null;
        }

        if (serialPort != null)
        {
            try
            {
                serialPort.Close();
            }
            catch (Exception)
            {
            }

            serialPort = null;
        }

        latestPressed = false;
        isPressed = false;
    }

    /// <summary>
    /// Runs on the background thread.
    /// Reads one line at a time and stores whether it was "1" or "0".
    /// </summary>
    private void ReadLoop()
    {
        while (keepReading)
        {
            try
            {
                string line = serialPort.ReadLine().Trim();

                if (line == "1")
                {
                    latestPressed = true;
                    receivedMessage = true;
                }
                else if (line == "0")
                {
                    latestPressed = false;
                    receivedMessage = true;
                }
            }
            catch (TimeoutException)
            {
            }
            catch (Exception)
            {
                keepReading = false;
            }
        }
    }

    /// <summary>
    /// Returns true while the glove button is held.
    /// </summary>
    public bool IsPressed()
    {
        return isPressed;
    }

    /// <summary>
    /// Returns true if the serial port opened successfully.
    /// </summary>
    public bool IsConnected()
    {
        return serialPort != null && serialPort.IsOpen;
    }
}
