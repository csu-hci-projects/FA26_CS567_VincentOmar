VR Gearbox Assembly

Build and run:

1. Use a VR-capable Windows PC, an OpenXR headset and two tracked controllers. Install Unity 6000.4.5f1 with Windows Build Support and open `Gearbox Assembly` in Unity Hub.
2. The repository lacks a package manifest. In Package Manager, install XR Interaction Toolkit 3.4.1, XR Plug-in Management 4.5.4, OpenXR 1.16.1, Input System 1.19.0, Universal RP 17.4.0 and Unity UI 2.0.0. Enable OpenXR for Windows in Project Settings.
3. Open `Assets/Scenes/SampleScene.unity`, set the participant ID on ExperimentManager, then press Play or use File → Build Profiles → Windows → Build and Run.
4. Preview the gearbox. Press A on the right controller to start guided assembly. Fit gears, shafts and handle, then press A again for independent assembly.

Results go to `Results/Observed` under the project or beside the executable by default. Stopping during preview produces no trial summary. Reversed gears count toward completion and log an orientation error.

Statistics:

Once you've run the experiment, you can look inside the results/observed folder, there will be a summary.csv which you can use to gather your data in a separate excel sheet. 

AI use:

ChatGPT assisted with C# code for trial tracking, CSV logging, gear rotation, socket checks and part recovery.


Work Split:

We did most of the work together, we didn't really split the work in terms of the experiments and VR experience build, so I don't think there is anything relevant to mention here. For the writing, we would split the sections, write our parts and then review each others sections.  
