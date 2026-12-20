# Pulse Rush • Afterlight

A Unity game about guiding light through three paths with a single horizontal gesture.

![Afterlight gameplay](docs/preview.png)

## Play in the editor

Open the repository in Unity **6000.0.71f1**. Allow the Package Manager to restore dependencies, including the Google Mobile Ads package from OpenUPM. Open [PulseRush.unity](Assets/PulseRush/Scenes/PulseRush.unity), press Play and select **Begin flow**. Drag horizontally or use the arrow keys.

## Design choices

The camera stays still so the player can read upcoming patterns. Each input opens two paths. The first session starts without a timer so players can learn the gesture before timing matters.

- [Pattern planner](Assets/PulseRush/Runtime/PatternPlanner.cs) selects obstacle patterns.
- [Flow progress](Assets/PulseRush/Runtime/FlowProgress.cs) separates campaign results, daily attempts and shared challenges.
- [Save store](Assets/PulseRush/Runtime/SaveStore.cs) handles local persistence.

## Verification

Run the Edit Mode suite in Unity Test Runner. The [standalone checks](Tools/CoreChecks) also support .NET 10 with the editor installation path supplied as `-p:UnityContents`. Device performance, ad delivery and store distribution are outside the scope of this source snapshot.
