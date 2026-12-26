# Wrecklemetry for Wreckfest 2

Wrecklemetry is a free Windows app that lets you see what your car is doing in Wreckfest 2. Drive a few laps, then replay the data to see where you lost speed, which wheels spun up or how the suspension handled a jump.

The app listens to the telemetry Wreckfest 2 sends to your PC. It draws live graphs and saves each run as a CSV file you can open later. You can leave it minimised while you race. It works with standard and modded cars and does not change their physics or setups. This is an independent fan project.

[Download Wrecklemetry for Windows](https://github.com/sbartuk/Wrecklemetry/releases/latest/download/Wrecklemetry-Windows.zip) · [Source and build instructions](#build-and-test)

![Driving graphs with example data](images/Driving.png)

## Getting started

1. Download the ZIP, extract the whole folder to a writable location and open **Wrecklemetry.exe**. Windows 10 or 11 with .NET Framework 4.8 is recommended. The app runs without installation.
2. Click **Example** for a simulated run, or press **End** to return to live recording.
3. For live data, run Wreckfest 2 once, then close it. Run **Enable Telemetry.cmd**. The helper only accepts a single recognised default player configuration. If you have custom settings, keep them and configure the Pino UDP feed for 127.0.0.1 port 23123 yourself.
4. Open Wrecklemetry and drive in Wreckfest 2. **Waiting** changes to **Live** when the first race packets arrive. Leave the app running while you drive. It can record while minimised.

## What can I learn from a run?

**Did the engine cut power in a slide?** Open **Powertrain**. Zoom in on the moment the revs dropped and move the cursor across it. Look at throttle, gear, RPM and torque at the same instant. If throttle stays high and torque stays steady as revs fall, horsepower will fall too. A sudden torque drop at steady throttle is a different clue. Check the gear change and rev limiter before drawing conclusions.

**Which wheels are losing grip?** Open **Traction**. Compare front and rear slip as you accelerate out of the corner. A wheel showing +50% is spinning about one and a half times as fast as it would when rolling freely. Use a straight section to compare front and rear driving force. The game reports what reaches the road, so this measurement alone cannot tell you the centre differential setting.

**What happens when I land a jump?** Find the landing in **Suspension** and compare travel and vertical load at all four corners. Open **Dampers** to see how much time each corner spent compressing and extending over the lap. Try one setup change, drive the same section again and compare the two recordings.

## Review a run

Each graph shows Max, Min and Avg for each visible channel in its own colour. These use every valid sample in the visible time window, even when the plot is zoomed out. Damper readouts show signed velocity in mm/s over the selected laps, including out-of-range speeds, with a time-weighted average.

- Choose **Example** to explore simulated graphs. Press **End** to return to the live feed.
- Use **Space** to pause the graphs. Recording continues while you review. **Fit run** shows the whole current segment.
- Hover over the graphs for synchronised readings. Zoom with the mouse wheel or **+** and **−**. Drag to pan. Click a channel name to hide or restore its line.
- Use **Recordings** to find your files and **Open CSV** to review a saved segment. **CSV on** toggles automatic recording. Close the app to stop receiving data.

## Laps and dampers

Green markers show the start of each lap and the time for the lap just completed. The gold marker shows the finish. At a standing start the first marker may appear once you have crossed the line, using the elapsed lap time to include the launch. **Laps** focuses the graphs on one lap. **Fit run** restores the full time axis.

**Dampers** shows the percentage of time each wheel spends in each suspension speed interval. The four charts share a vertical scale. Choose **All laps** to analyse timed laps together, or pick one lap from the menu. If there are no laps, the full recording is used. Hover over a bar for its velocity interval and percentage.

- Left of zero is rebound. Right of zero is bump (compression). Still time is reported separately.
- **Split** selects the slow/fast threshold in mm/s. This is a display setting. It defaults to 100 mm/s and does not change the vehicle.
- **Range** sets the visible velocity limits. The default is ±1,000 mm/s. The band percentages include samples beyond the limits, which are also reported as **Outside range**.
- New recordings include the game's suspension velocity. Wrecklemetry checks its direction against changes in compression. If the direction is unclear, or you open an older recording, Wrecklemetry estimates speed from the change in suspension travel between samples. The source appears above the charts. Intervals longer than 100 ms are skipped. These measurements describe suspension travel and may differ from physical damper shaft speed.
- Older recordings have no explicit finish flag. Wrecklemetry infers the finish from a frozen final lap clock and zero progress after the line.

![Damper histograms with example data](images/Dampers.png)

## Four-wheel drive

On a level straight, try a standing start, then a smooth pull from 30 to 100 km/h at 70–80% throttle. Use **Traction** to compare left and right wheel slip at each axle. A positive 100% slip reading indicates a wheel spinning twice as fast as free rolling. A locked wheel reads −100%.

The 75% line is a fixed reference for comparing rear bias. The plotted share uses longitudinal force at the rear tyres divided by the total at all four tyres. Tyre grip, weight transfer and differential behaviour affect the result. It cannot establish the internal torque split.

The footer sums the magnitudes of the axle forces across the visible qualifying samples and shows the rear percentage after 15 samples. It filters for forward gears, speed of at least 15 km/h, throttle of at least 65%, little steering and braking, low lateral acceleration, four loaded wheels, and no more than 15% absolute slip per wheel. Both axles must act in the same direction with at least 1,000 N combined. Gaps during heavy wheelspin are expected. The slip graphs remain visible.

## Other views

- **Driving** shows speed, revs, gears, steering and pedals.
- **Powertrain** compares road and driveline speeds with RPM, the limiter, torque and horsepower. Use this for the School Bus 2000 V8.
- **Suspension** shows load, travel and camber per wheel.
- **Dynamics** shows acceleration, yaw, slip angles, wheel RPM and lateral tyre forces.
- **Temperatures** shows engine heat, oil and manifold pressures, and any available inner and tread temperatures. Only positive Kelvin readings are converted to Celsius. Missing readings leave blank CSV cells.

## Local settings

Wrecklemetry reads the Wreckfest 2 Pino revision 7 main packet on 127.0.0.1 port 23123. It saves numeric player data in the Recordings folder. A pause in data of two seconds, a vehicle or circuit change, a session restart or 108,000 samples can start a new file. Old files stay on disk until you remove them.

With the game closed, **Restore Telemetry.cmd** restores the backed-up player settings and **Enable Telemetry.cmd** re-enables the local feed. Both helpers check the original settings and stop if the file has changed unexpectedly. No dedicated server is needed.


## Build and test

Run **Build.cmd** in a Windows checkout to compile the five C# files using the .NET Framework 4.x compiler. Close the app before rebuilding. Run **Build.cmd test** to check UDP decoding over loopback, CSV replay, lap timing, graph summaries, menus and preview rendering. Test output goes to a new folder under Checks. You can also launch Wrecklemetry.exe with a recording path as its first argument.

## Privacy

The app receives packets on the local machine. Recordings, test files and your telemetry configuration backup stay on your computer. Keep the backup beside the restore helper if you move the app. No game files are included.

