# Catnap Roundup

A cozy little arcade game: herd every cat into bed before its timer runs out.
One to three players, 30 levels across three maps, and bonus rounds on the moon and on Mars.

![The Cozy Room](docs/cozy-room.png)
![Moon bonus round](docs/moon-bonus.png)

## How to play

- **Mouse:** click the floor to walk there, then click a cat inside your circle to send it to bed.
- **Controller:** left stick or d-pad to move, X (or A) to catch the nearest cat in your circle.
- Every cat has its own timer. Get them all into the bed before any timer hits zero.
- **Multiplayer:** player 1 uses the mouse; players 2 and 3 each need a controller. Most points wins.

### Points and the bonus rounds

| What | Points |
| --- | --- |
| Cat tucked in | 10 + seconds left on its timer |
| Moon shard | 25 |
| Moon cat (bonus round) | 100 |
| Every moon cat tucked in early | 20 per second left |
| Mars rock | 15 |
| Mars cat (bonus round) | 50, plus 25 for every second its timer is under 10 |
| Golden cat | 4x whatever that cat would have paid |

Moon shards pop up at random during levels. Collect 10 and the next level you clear sends everyone
to the moon in space suits for a 30-second bonus round.

Mars rocks pop up the same way. Collect 25 and the next level you clear sends everyone to Mars. Every Mars cat
has its own timer and pays more the lower that timer gets (up to 275 with one second left), but a cat whose
timer reaches zero runs off and pays nothing. You cannot lose on Mars. If both trips are ready, the moon comes first.

Very rarely (about 1 cat in 50) a cat turns up golden. Catch it for four times the points.

Points from a level only count once you clear it.

## Download and run

Grab the archive for your system from the Releases page. Nothing else needs installing.

- **Windows (64-bit):** unzip `CatnapRoundup-windows-x64.zip` and run `CatnapRoundup.exe`.
  Windows SmartScreen may warn about an unknown publisher: choose "More info", then "Run anyway".
- **macOS:** unzip `CatnapRoundup-macos-arm64.zip` (Apple Silicon) or `CatnapRoundup-macos-x64.zip` (Intel).
  The app is not notarized by Apple, so the first launch is blocked: open System Settings → Privacy & Security,
  scroll down and click "Open Anyway" (on macOS 14 and earlier, right-click the app and choose "Open" instead).
  If that does not work, run `xattr -dr com.apple.quarantine "Catnap Roundup.app"` in Terminal.
- **Linux (x64):** extract `CatnapRoundup-linux-x64.tar.gz` and run `CatnapRoundup/CatnapRoundup`.

## Build from source

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```bash
cd desktop
dotnet run                    # play straight from source
./package.sh                  # build archives for all four platforms into desktop/release/
./package.sh win-x64          # or just one: linux-x64, win-x64, osx-arm64, osx-x64
```

`package.sh` needs bash and `zip`, and can build every platform from Linux or macOS.

## Credits

- Built with [raylib](https://www.raylib.com/) through [Raylib-cs](https://github.com/raylib-cs/raylib-cs).
- Font: Mochiy Pop One, under the SIL Open Font License (`desktop/assets/OFL.txt`).

## License

The game is released under the MIT License (see `LICENSE`). The font keeps its own license, listed above.
