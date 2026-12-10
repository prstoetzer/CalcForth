# Games

Games of different kinds for the PicoCalc. Open them from the Games tile of
the [menu](../README.md), or on their own:

```forth
INCLUDE apps/games/games.fs
GAMES
```

| | | |
|---|---|---|
| ![Klondike](images/klondike.png) | ![Mines](images/mines.png) | ![Reversi](images/reversi.png) |
| ![Blocks](images/blocks.png) | ![2048](images/merge.png) | ![The games](images/games.png) |

| Game | Word | How it goes | Keys |
|---|---|---|---|
| Snake | `SNAKE` | eat the apples and grow; a wall or your own tail ends it, and it speeds up as you grow | arrows steer, P pauses |
| Breakout | `BREAKOUT` | knock out the bricks; where the ball meets the bat sets its angle | hold the arrows, Space or Up serves, P pauses |
| Lander | `LANDER` | land on the pad, upright and slowly, before the fuel runs out; each landing makes the next harder | Up fires the engine, Left and Right turn |
| Blocks | `BLOCKS` | fill whole lines with the falling shapes; faster every ten lines | Left and Right move, Up turns, Down drops a row, Space to the bottom, P pauses |
| 2048 | `MERGE` | slide the tiles; two with the same number join | arrows |
| Mines | `MINES` | 40 mines in a 16 by 16 field; numbers say how many touch a square; the first square is safe | arrows, Space or Enter opens (on a number with its mines flagged, the squares around), F flags |
| Code breaker | `CODEBREAK` | find the hidden code of four colours in ten tries; white pegs are right and in place, grey ones right but elsewhere | 1 to 6 colours, Backspace, Enter tries |
| Reversi | `REVERSI` | against the PicoCalc: trap the other side's discs between yours to turn them over | arrows, Space or Enter places |
| Klondike | `KLONDIKE` | patience: build the suits up from ace to king; in the columns, down in alternating colours | arrows choose a pile, Space or Enter picks up and puts down, D draws, A moves all it can to the suits, U undoes, N deals again |
| Blackjack | `BLACKJACK` | closer to 21 than the dealer, who stands on 17; a blackjack pays 3 to 2; start with 100 chips | Left and Right bet, Enter deals, H hits, S stands, D doubles |
| Hangman | `HANGMAN` | guess the word a letter at a time; six wrong letters and the man is hanged | letters |

Esc stops each game. The best scores are kept on the SD card in
`apps/games/high.txt`.
