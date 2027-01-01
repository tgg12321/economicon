# The sample scene

`dotnet run --project samples/SampleScene.Run -- --window` opens it. To show it to somebody who is not at the PC, record
it:

```
dotnet run --project samples/SampleScene.Run -c Release -- --record scene.mp4 --seconds 5 --size 1280x720
```

It prints what it made, and the video stays under 30 MB. `SampleSceneRun.Recording.cs` is all a game needs for it: a host
without a window, its simulation started with a `RecordingClock`, and one call to `RecordFrames`. How that works, and how
to record while somebody plays: [recording video](../../docs/guide/recording-video.md).
