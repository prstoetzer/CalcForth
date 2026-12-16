# Games

Games of many kinds for the PicoCalc: arcade games, puzzles, chess and
reversi, four card games, words, and text adventures. Open them from the Games tile of
the [menu](../README.md), or on their own:

```forth
INCLUDE apps/games/games.fs
GAMES
```

| | | |
|---|---|---|
| ![Chess](images/chess.png) | ![Sudoku](images/sudoku.png) | ![FreeCell, deal 617](images/freecell.png) |
| ![Spider](images/spider.png) | ![Klondike](images/klondike.png) | ![The capitals quiz](images/quiz.png) |
| ![Mines](images/mines.png) | ![Reversi](images/reversi.png) | ![Blocks](images/blocks.png) |
| ![2048](images/merge.png) | ![A story in the Z-machine (a test story)](images/zmachine.png) | ![The games](images/games.png) |

| Game | Word | How it goes | Keys |
|---|---|---|---|
| Snake | `SNAKE` | eat the apples and grow; a wall or your own tail ends it, and it speeds up as you grow | arrows steer, P pauses |
| Breakout | `BREAKOUT` | knock out the bricks; where the ball meets the bat sets its angle | hold the arrows, Space or Up serves, P pauses |
| Lander | `LANDER` | land on the pad, upright and slowly, before the fuel runs out; each landing makes the next harder | Up fires the engine, Left and Right turn |
| Blocks | `BLOCKS` | fill whole lines with the falling shapes; faster every ten lines | Left and Right move, Up turns, Down drops a row, Space to the bottom, P pauses |
| 2048 | `MERGE` | slide the tiles; two with the same number join | arrows |
| Mines | `MINES` | 40 mines in a 16 by 16 field; numbers say how many touch a square; the first square is safe | arrows, Space or Enter opens (on a number with its mines flagged, the squares around), F flags |
| Sudoku | `SUDOKU` | fill the grid so that every row, column and 3 by 3 box holds 1 to 9 once; each puzzle is made here, easy, medium or hard, with one answer; an unfinished one is kept for next time | arrows, 1 to 9, 0 or Del clears, P pencil marks, C shows mistakes, H a hint, N a new puzzle |
| Code breaker | `CODEBREAK` | find the hidden code of four colours in ten tries; white pegs are right and in place, grey ones right but elsewhere | 1 to 6 colours, Backspace, Enter tries |
| Chess | `CHESS` | against the PicoCalc, with all the rules (castling, en passant, promotion, the draws) and five levels | arrows, Enter picks up and puts down (the moves are marked), U takes back, F turns the board, L the level, S swaps sides, H a hint, N a new game |
| Reversi | `REVERSI` | against the PicoCalc: trap the other side's discs between yours to turn them over | arrows, Space or Enter places |
| Klondike | `KLONDIKE` | patience: build the suits up from ace to king; in the columns, down in alternating colours | arrows choose a pile, Space or Enter picks up and puts down, D draws, A moves all it can to the suits, U undoes, N deals again |
| FreeCell | `FREECELL` | patience: build the suits up on the four piles; in the columns, down in alternating colours; four free cells hold a card each. The deals are numbered as in the Windows game | arrows choose a pile, Space or Enter picks up and puts down (the same pile again sends a card home or to a cell), U undoes, N another deal, G a deal by its number |
| Spider | `SPIDER` | patience with two packs: build runs from king to ace in one suit; a whole run leaves the table. One, two or four suits | arrows choose a column, Space or Enter picks up and puts down, D deals a row, U undoes, S the suits for the next deal |
| Blackjack | `BLACKJACK` | closer to 21 than the dealer, who stands on 17; a blackjack pays 3 to 2; start with 100 chips | Left and Right bet, Enter deals, H hits, S stands, D doubles |
| Hangman | `HANGMAN` | guess the word a letter at a time; six wrong letters and the man is hanged | letters |
| Capitals quiz | `QUIZ` | ten questions on the countries of the world and their capitals, from the atlas, four answers to each | Up and Down or 1 to 4, Enter answers |
| Adventures | `ZMACHINE` | a Z-machine, for Infocom's text adventures and the many written since in Inform: story files of versions 3, 4, 5, 7 and 8 | type commands; save, restore, restart and quit as the story has them |
| CHIP-8 | `CHIP8` | a CHIP-8 and SUPER-CHIP interpreter, for the little games of the 1970s COSMAC VIP and the many written since | the keypad on 1-4, Q-R, A-F and Z-V; + and - the speed, Tab the rules, P pauses |

Esc stops each game. The best scores are kept on the SD card in
`apps/games/high.txt` (for Sudoku and FreeCell, the fastest time and the
fewest moves).

## Chess

The PicoCalc searches with alpha-beta and iterative deepening, looking at
captures to the end, and weighs the pieces and where they stand with
Tomasz Michniewski's simplified evaluation tables. Level 1 looks one move
ahead and answers at once; each level looks a move further and may take
1.5 seconds more, up to level 5. Castle by moving the king two squares;
a pawn that reaches the far side asks what it becomes. A game is drawn by
stalemate, by fifty moves with no capture or pawn move, or with too few
pieces to mate.

## FreeCell

Deal 1 is the Windows game's game number 1, and so on up to 32000, so a
deal can be played again, or compared; G asks for one, N deals one at
random. Several cards in order move together when there is room for them
(one more than the free cells, twice that for each empty column), and
cards that nothing else can need go home by themselves. The fewest moves
for a win is kept as the best score.

## Adventures

`ZMACHINE` plays story files: Infocom's games (Zork, Planetfall, The
Hitchhiker's Guide to the Galaxy...) if you have them, and the hundreds of
free ones written since in Inform and other systems, many of them on the
Interactive Fiction Archive (ifarchive.org). None come with CalcForth:
copy them (`.z3`, `.z4`, `.z5`, `.z7`, `.z8`, or `.dat`) into
`apps/games/stories/` on the SD card, and choose one when it starts.

It follows Graham Nelson's Z-Machine Standards Document (1.1) for
versions 3, 4, 5, 7 and 8 of the Z-machine, with the status line of
version 3 games, the upper window of later ones (as text), word wrapping
and `[MORE]` when a screenful has gone by. `save` and `restore`
keep games in the same folder (`name.sav`), and `restart` starts again.
Sound, pictures, colours, other fonts and timed input are left out, and
there is no `undo`. The story's dynamic memory is kept in memory, and the
rest read from the SD card a page at a time as it is needed, so even large
games fit on a Pico.

## CHIP-8

![The keypad test, with the keypad's 5 held](images/chip8.png)

`CHIP8` runs programs written for CHIP-8, the little language of the COSMAC
VIP computer of 1977, and for SUPER-CHIP, its larger-screen successor:
games such as Pong, Space Invaders and Tetris clones, and many more
written since. None come with CalcForth apart from a keypad test
(`apps/games/chip8/keypad.ch8`); many are free to share, in the CHIP-8
Archive for one. Copy `.ch8` files (`.sc8` for SUPER-CHIP) into `/chip8`
on the SD card, and choose one when it starts; **K** on the first page
shows which key is which.

The machine's sixteen keys are on the PicoCalc's keyboard as they sit on a
VIP's keypad:

| PicoCalc | 1 | 2 | 3 | 4 | Q | W | E | R | A | S | D | F | Z | X | C | V |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| CHIP-8 | 1 | 2 | 3 | C | 4 | 5 | 6 | D | 7 | 8 | 9 | E | A | 0 | B | F |

While a program runs, **+** and **-** change its speed, **P** pauses, and
**Tab** switches between the two sets of rules programs were written for,
the original CHIP-8's and SUPER-CHIP's, which differ in a few
instructions; a `.sc8` program starts with SUPER-CHIP's. Sound is a tone
while the program's sound timer runs.

