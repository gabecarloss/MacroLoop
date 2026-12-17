# MacroLoop

Record what you do in a game, **on the keyboard or on an Xbox controller**, and replay it in a loop. Works for any repetitive cycle: grinding XP, repeating a race, redoing a mission.

- **Nothing to install.** A single `.exe`, built with the C# compiler that already ships with Windows.
- **Doesn't touch the game.** It never reads or changes any game's files or memory. It only simulates key presses, just as if you were pressing them.

---

## Quick start (3 steps)

1. **Build:** double-click `build.cmd`. It creates `MacroLoop.exe`.
2. **Record:** open `MacroLoop.exe` and the game. Click on the game and press **F8**. The first time, this only identifies the game. Press **F8** again to start recording, play the cycle, and press **F8** to save.
3. **Replay:** press **F9**. The macro repeats the cycle until you press **F9** again.

If you record with a **controller**, set up `config.ini` first. See [Using a controller](#using-a-controller).

## Keys

| Key | What it does | Sound |
|-----|--------------|-------|
| **F8** | Start / stop recording | high beep = recording, low beep = saved |
| **F9** | Turn the loop on / off | 2 beeps = on, 1 low beep = off |
| **F10** | Close MacroLoop | |

---

## How to record a good cycle

The macro can't see the screen. It only replays what you did, at the same pace. So:

1. **Start at a point that's easy to get back to**, for example the menu right before starting the match.
2. **End at exactly that same point.** Play the whole cycle, then navigate the menus back to the screen where you started. Only then press F8.
3. **Wait a little longer on loading screens** before pressing the next button. If a load takes longer during replay, that margin keeps the loop in sync.
4. **Watch 2 or 3 cycles** before leaving it alone.

---

## Using the keyboard

Nothing to configure. Press F8 and play normally on the keyboard.

## Using a controller

Windows doesn't let a program simulate an Xbox controller without installing a driver. So MacroLoop **reads your controller while recording** and, on replay, **presses the keyboard keys that perform the same actions**. You just have to tell it which key matches each button.

**Step by step:**

1. Plug in the controller and open `MacroLoop.exe` once. It creates `config.ini`.
2. In the game, open the **controls/keyboard settings** and check which key does each action (jump, sprint, menu...).
3. Open `config.ini` in Notepad and, next to each controller button, write the key that performs the same action:

   ```ini
   [Botoes]
   A=Space
   B=Right
   Start=Esc

   [Analogico esquerdo]
   LUp=W
   LDown=S
   LLeft=A
   LRight=D
   ```

   Leave empty whatever you don't use. If you move with the **analog stick**, fill in the stick section, not just the D-pad one.
4. **Test it:** with MacroLoop open and idle, press buttons on the controller. The window shows which key each one will become:

   ```
   Controle: A  ->  Space
   Controle: LB  ->  (sem tecla no config.ini)
   ```

   (`sem tecla no config.ini` means "no key set in config.ini".)
5. Done: record with F8 while playing on the controller. If you use a button with no key set, the macro warns you when saving.

**Button names in `config.ini`:**

| Buttons | D-pad | Left stick | Right stick |
|---------|-------|------------|-------------|
| `A B X Y` `LB RB` `LT RT` `Start Back` `LS RS` (stick clicks) | `DUp DDown DLeft DRight` | `LUp LDown LLeft LRight` | `RUp RDown RLeft RRight` |

**Accepted key names:** letters, numbers, `Space`, `Enter`, `Esc`, `Tab`, `Backspace`, `Ctrl`, `Shift`, `Alt`, `RCtrl`, `RShift`, `RAlt`, arrows (`Up`, `Down`, `Left`, `Right`, or `up arrow`, `right arrow`...), `Insert`, `Delete`, `Home`, `End`, `PageUp`, `PageDown`, `F1`-`F7`, `F11`, `F12`, `Num0`-`Num9`, `NumEnter`, and punctuation (`Comma`, `Period`, `Slash`...). Case and spaces don't matter.

You can edit `config.ini` while MacroLoop is open: it reloads the file every time you turn the loop on.

---

## `config.ini`

```ini
Processo=game_name
```

`Processo` (process) is the name of the game's `.exe`, without `.exe`. You don't need to look it up: leave it empty, click on the game and press F8, and MacroLoop fills it in for you. To switch games, clear the value and do it again.

---

## Design decisions (and why)

- **Replay is always done through the keyboard.** Simulating a controller would require installing a driver (such as ViGEmBus). The keyboard works on any Windows machine with nothing to install, and almost every PC game accepts keyboard input. The trade-off: if you record on a controller, you have to set up the mapping.
- **Keyboard and controller are recorded at the same time.** There's no "keyboard mode" or "controller mode" to pick: just play your way. You can even mix both.
- **The analog stick becomes all-or-nothing.** A key has no in-between, so tilting the stick more than halfway counts as pressing the key. Moving and turning work, but fine precision movements are lost.
- **The keyboard is only recorded while the game is in focus.** Anything you type in another window during recording never ends up in the file. This protects your privacy and avoids replaying keys in the wrong place.
- **Replay pauses on its own outside the game.** If you Alt+Tab, the macro releases every key and waits, so it doesn't start "typing" into another program. When the game is back in focus, it continues where it left off.
- **F8, F9 and F10 use Windows' official hotkey API** (`RegisterHotKey`), which works with the game in fullscreen. While MacroLoop is open, those keys don't reach the game.
- **Everything is plain text.** `config.ini` and `gravacao.txt` (the recording) open in Notepad. To keep several recordings, just copy `gravacao.txt` under another name.
- **Open source, built by you.** The repository doesn't ship a ready-made `.exe`: you build it from `MacroLoop.cs`, which you can read in full first.

---

## Limitations

- The game must accept keyboard input.
- The mouse isn't recorded.
- The macro can't see the screen: loading times that vary a lot or unexpected screens (notifications, pop-ups) can knock the loop out of sync.
- The PC must stay on, with the screen unlocked and the game in focus.
- The program's messages and `config.ini` comments are in Portuguese.

## Antivirus

The `.exe` isn't digitally signed and it simulates key presses, so some antivirus software may be suspicious of it. The full source code is in `MacroLoop.cs`, and you build the `.exe` yourself with `build.cmd`.

## Disclaimer

Many online games forbid macros in their terms of service, and some detect simulated input. Use it in single-player or offline games, at your own risk.

## Files

| File | What it is |
|------|------------|
| `MacroLoop.cs` | Source code |
| `build.cmd` | Builds `MacroLoop.exe` |
| `config.ini` | Game and controller mapping |
| `gravacao.txt` | Your recording (created when you record, kept out of Git) |
