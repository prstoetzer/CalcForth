\ games.fs -- a menu of games of different kinds. Each game is loaded from
\ the SD card when chosen and forgotten when it ends.
\   INCLUDE apps/games/games.fs   then   GAMES
\ Each game can also be loaded on its own: INCLUDE apps/games/snake.fs  SNAKE
\ Best scores are kept in apps/games/high.txt.

REQUIRE apps/lib/require.fs
REQUIRE apps/lib/game.fs
REQUIRE apps/lib/launch.fs
DECIMAL

CREATE GAME-MENU
  ," " ," Arcade" ," "
  ," snake" ," Snake" ," eat, grow, don't bite yourself"
  ," breakout" ," Breakout" ," knock out the bricks"
  ," lander" ," Lander" ," land gently on the pad"
  ," chip8" ," CHIP-8" ," the old games of the COSMAC VIP"
  ," " ," Puzzles" ," "
  ," blocks" ," Blocks" ," fill lines with falling blocks"
  ," merge" ," 2048" ," slide and join the tiles"
  ," mines" ," Mines" ," clear the field by logic"
  ," codebreak" ," Code breaker" ," find the hidden colours"
  ," sudoku" ," Sudoku" ," one to nine in every row"
  ," " ," Board games" ," "
  ," chess" ," Chess" ," play the PicoCalc"
  ," reversi" ," Reversi" ," outflank the PicoCalc"
  ," " ," Cards" ," "
  ," klondike" ," Klondike" ," patience: build up the suits"
  ," freecell" ," FreeCell" ," patience with four free cells"
  ," spider" ," Spider" ," patience: runs from king to ace"
  ," blackjack" ," Blackjack" ," beat the dealer to 21"
  ," " ," Words and stories" ," "
  ," hangman" ," Hangman" ," guess the word"
  ," quiz" ," Capitals quiz" ," countries and their capitals"
  ," zmachine" ," Adventures" ," play Infocom-style story files"
  0 C, 0 C, 0 C,

: GAMES ( -- )  GAME-MENU S" apps/games/" S" Games" LAUNCHER ;
