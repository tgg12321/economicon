# Recording video from a game

The engine makes an .mp4 that phones and browsers play, in two ways. Nothing is downloaded or shipped for it: the video
is encoded by Windows itself, on the graphics card where it can.

## While the player plays

Put two calls on a key. The file is opened and finished in the background, and no frame waits for it.

```csharp
if (host.Recording is { IsOver: false })
{
    host.StopRecording();
}
else
{
    host.StartRecording(Path.Combine(videos, "my-game.mp4"));
}
```

`host.Recording` says how it stands: its state, the encoder, pictures written and left out, bytes, and a `Message` to
show the player where there is something to tell. The same is in the frame report an agent reads (`host:frame`, under
`recording`). It starts as `Starting` while the encoder opens, which takes about two seconds on some graphics cards, and
the video begins when it turns to `Recording`.

`CancelRecording` removes what there is. Closing the host finishes the file first. A window resized while it is recorded
keeps the video's size, with black bars where the shape differs.

## Frame by frame, with no window

For a trailer or a picture of a change: the same input gives the same frames, however busy the PC is, usually faster than
it plays.

```csharp
using var host = new GameHost(log, renderer, 1280, 720, art: art);   // no window title, so no window
host.StartSimulation(workers, capacity, payloadBytes, build, new RecordingClock());
var made = host.RecordFrames(new FramesToRecord
{
    Path = "trailer.mp4",
    Frames = 10 * 30,
    BeforeFrame = (number, time) => camera.MoveTo(time),
    StillWaitingFor = () => text.GlyphsPending > 0 ? "letters" : null,
    Progress = now => Console.WriteLine($"{now.FramesWritten} of {now.FramesAskedFor}"),
});
Console.WriteLine(made);
```

- **Time is `frame.Time`.** Draw everything that moves at `ViewFrame.Time` (and give it to `Renderer.UseTime`), never at a
  clock of your own. Live it is the time since the host was made; here it comes from the frame's number.
- **The simulation needs a `RecordingClock`.** It then runs no tick by itself: each frame runs the ticks its time calls
  for, at the speed the game asked for. An order given in `BeforeFrame` lands before those ticks.
- **No frame is half drawn.** A frame is drawn again until every texture and mesh is on the graphics card and
  `StillWaitingFor` is null. So a view may draw one frame more than once: move things by time, not by counting draws, and
  do not send the card something new at every draw.
- Work the game does on threads of its own is the game's to name in `StillWaitingFor`.
- A `CancellationToken` as the second argument gives it up.

## Settings

`RecordingSettings`, or a def of type `engine:recording` that a pack holds and a mod can patch (`PackRecordingSettings`).
`FfmpegProgram` is in code only, so that no mod chooses a program to run.

| Setting | Unit | Range | Default | What it does |
|---|---|---|---|---|
| `width`, `height` | pixels | 64 to 4096, 0 | 0 | The video's size. 0 takes the picture's own, or keeps its shape when the other is given. |
| `picturesPerSecond` | pictures | 1 to 120 | 30 | How smooth it is. 60 looks better in motion and is about 1.4 times the size. |
| `quality` | of 100 | 1 to 100 | 75 | How good it looks. Each 25 more doubles the size; 75 is about 4.5 megabits a second at 720p. |
| `largestFileMegabytes` | million bytes | 0 to 100,000 | 0 | The largest file. Frame by frame the quality is lowered to fit; live the video ends before it. 0 is no limit, 30 suits most chat apps. |
| `encoder` | | `automatic`, `graphicsCard`, `software`, `ffmpeg`, `pictures` | `automatic` | What makes the file: this one, or the next in this order that works. |
| `framesHeldAtOnce` | pictures | 2 to 16 | 6 | Pictures on their way from the graphics card. More rides out a busy moment and costs memory: 3.7 MB each at 720p. |
| `keyframeSeconds` | seconds | 1 to 10 | 2 | How finely a player can jump in the video. |
| `longestWaitSeconds` | seconds | 1 to 3600 | 30 | How long one frame may take to be whole before recording frame by frame gives up and says what is missing. |

## Where there is no encoder

Outside Windows, or where Windows has none for this size (its own stops at about 4096 x 2304, and at 60 pictures a second
in 4K), an ffmpeg on PATH (or the one in `FfmpegProgram`) is run as a program of its
own. Without that either, the recording is a folder of numbered PNG files and `Message` says how they become a video. The
size limit is for a video and not for such a folder.

Until it is whole a file has `.part` after its name. A recording that fails or is cancelled leaves nothing behind, and
never touches an older video of the same name.

## Try it

```
dotnet run --project samples/SampleScene.Run -c Release -- --record scene.mp4 --seconds 5 --size 1280x720
```
