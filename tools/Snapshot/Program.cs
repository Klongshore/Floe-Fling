using FloeFling.Core;
using FloeFling.Core.Graphics;

// Renders screens of the game to PNG files so they can be looked at without Windows.
// Usage: Snapshot <outDir> [scale]
var outDir = args.Length > 0 ? args[0] : "snap";
int scale = args.Length > 1 ? int.Parse(args[1]) : 2;
Directory.CreateDirectory(outDir);
var canvas = new Canvas(Game.ScreenWidth, Game.ScreenHeight);
void Save(string name) => File.WriteAllBytes(Path.Combine(outDir, name + ".png"), PngEncoder.Encode(canvas, scale));

var store = new MemoryRecordStore();
var game = new Game(store, new SilentSound(), () => 0.1);
game.Advance(0.5);
game.Render(canvas); Save("00-title");
game.KeyDown(GameKey.Help); game.Render(canvas); Save("01-help");
game.KeyDown(GameKey.Enter);
game.KeyDown(GameKey.Enter);
game.Advance(0.3); game.Render(canvas); Save("02-perched");

// find when the puffin reaches the sweet spot, then replay with a perfect swing
var probe = new Throw(game.Course, 0.1); probe.Start();
while (probe.X < Throw.SweetX) probe.Step();
double swingAt = probe.Time - Throw.ContactDelay;

void Frame(double secs) { for (int i = 0; i < (int)(secs / Throw.Dt); i++) { game.StepOnce(); } game.Advance(0.0001); }

game.KeyDown(GameKey.Action); // send
int shot = 3;
bool swung = false, cueSaved = false;
double nextShot = 0.9;
while (!game.Throw.IsOver && game.Throw.Time < 60)
{
    if (!swung && game.Throw.Time >= swingAt) { game.KeyDown(GameKey.Action); swung = true; }
    if (game.Throw.Phase == Phase.Flying && game.Throw.Vy < -6 && game.Throw.Y < 14 && game.Throw.FlapsLeft > 0) game.KeyDown(GameKey.Action);
    game.Advance(1.0 / 60);
    if (game.Throw.Time >= nextShot && shot < 12)
    {
        game.Render(canvas); Save($"{shot:00}-t{game.Throw.Time:0.0}-{game.Throw.Phase}");
        shot++;
        nextShot += game.Throw.Time < 2.6 ? 0.55 : 1.6;
    }
    if (!cueSaved && game.Throw.OverCue) { game.Render(canvas); Save("cue"); cueSaved = true; }
    if (swung && game.Throw.SwingTime is > 0.04 and < 0.06) { game.Render(canvas); Save("swing"); }
}
for (int i = 0; i < 90; i++) game.Advance(1.0 / 60);
game.Render(canvas); Save("20-results");
Console.WriteLine($"dist {game.Throw.Distance:0.0} grade {game.Throw.Grade} end {game.Throw.EndReason}");
game.KeyDown(GameKey.Escape); game.Advance(0.1); game.Render(canvas); Save("21-title-after");
