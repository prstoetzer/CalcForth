# Programming the PicoCalc in Forth

A tutorial for [CalcForth](../../README.md) 1.3.1 on the ClockworkPi PicoCalc: the Forth language, the PicoCalc's screen, keyboard, sound and files, and networking on the Pico 2 W.

## Contents

- [Preface](#preface)
- Part I. The Forth language
  - [1. First steps](#1-first-steps)
  - [2. The stack](#2-the-stack)
  - [3. Arithmetic](#3-arithmetic)
  - [4. Defining words](#4-defining-words)
  - [5. Decisions](#5-decisions)
  - [6. Loops](#6-loops)
  - [7. Variables, constants and memory](#7-variables-constants-and-memory)
  - [8. Characters and strings](#8-characters-and-strings)
  - [9. Words that make words](#9-words-that-make-words)
  - [10. Floating point](#10-floating-point)
  - [11. Local variables and errors](#11-local-variables-and-errors)
  - [12. Bigger programs](#12-bigger-programs)
- Part II. The PicoCalc
  - [13. Files and the editor](#13-files-and-the-editor)
  - [14. The console](#14-the-console)
  - [15. Graphics](#15-graphics)
  - [16. Keyboard, time and games](#16-keyboard-time-and-games)
  - [17. Sound](#17-sound)
  - [18. The PicoCalc's hardware](#18-the-picocalcs-hardware)
- Part III. The network
  - [19. Getting online](#19-getting-online)
  - [20. Talking to other computers](#20-talking-to-other-computers)
  - [21. The web](#21-the-web)
  - [22. Working from a computer](#22-working-from-a-computer)
- Appendices
  - [Appendix A. Quick reference](#appendix-a-quick-reference)
  - [Appendix B. Answers to the exercises](#appendix-b-answers-to-the-exercises)
  - [Appendix C. Where next](#appendix-c-where-next)

## Preface

This book teaches Forth from the first keystroke to programs that draw, play music and talk to the internet, using CalcForth on the ClockworkPi PicoCalc. No programming experience is assumed, and if you already know Forth, Part II and Part III show what the PicoCalc adds.

Forth is small enough to understand completely. The whole language is a dictionary of words and a stack of numbers. You extend the language by defining new words, and from then on they work exactly like the built-in ones.

### What you need

- A PicoCalc running CalcForth 1.3.1. Use `calcforth-pico.uf2` with a Raspberry Pi Pico, `calcforth-pico2.uf2` with a Pico 2, and `calcforth-pico2w.uf2` with a Pico 2 W.
- An SD card, from Chapter 13 on, to keep your programs.
- For Part III, a Pico 2 W and a 2.4 GHz Wi-Fi network.

No PicoCalc to hand? CalcForth also builds as a Linux program with a simulated PicoCalc screen. Everything in Parts I and II runs on it, and Chapter 22 explains how to build it.

### How the book is organised

| Part | Chapters | What it covers |
|---|---|---|
| I. The Forth language | 1 to 12 | The stack, arithmetic, defining words, decisions, loops, memory, strings, defining words that make words, floating point, errors, larger programs |
| II. The PicoCalc | 13 to 18 | Files and the screen editor, the console, graphics and pictures, the keyboard and games, sound and music, the hardware and its settings |
| III. The network | 19 to 22 | Wi-Fi, TCP, UDP and SSH, the web, and using the PicoCalc from a computer |

Part I is standard Forth-2012, so what you learn there works on other Forth systems too. Parts II and III use words that only CalcForth has.

### Conventions

Code blocks show what you type at the prompt, pressing Enter at the end of each line. A backslash starts a comment, which runs to the end of the line; you never need to type comments.

When a line prints something, a comment with an arrow shows what appears:

```forth
2 3 + .       \ → 5
```

CalcForth answers `ok` after every line it has finished, and the listings leave that out. Words are shown in capitals, as the standard writes them, but CalcForth ignores case: `dup` and `DUP` are the same word.

Comments in parentheses such as `( n1 n2 -- sum )` are stack comments. They show what a word takes from the stack and what it leaves there, and Chapter 2 explains them.

Most chapters end with exercises. The answers are in Appendix B.

### Keys to know

| Key | What it does |
|---|---|
| Enter | runs the line you typed |
| Up and Down arrows | bring back earlier lines |
| Tab | completes a word name |
| Brk (Shift+Esc) or Ctrl-C | stops a program that is running |

Every example in this book was run through CalcForth before it went in, and the arrows show the output it actually gave. The few that cannot run unattended, because they wait for a key, run until you stop them or need the PicoCalc's own hardware, say so in a comment on their first line.

## 1. First steps

Switch the PicoCalc on and CalcForth shows a banner, then waits for you to type. There is no prompt symbol: the cursor on an empty line means it is ready.

The banner names the version and the chip, says how much dictionary space is free, and reports on the SD card and the keyboard controller. On a Pico 2 W it also says whether Wi-Fi is joining a saved network.

### Numbers and the dot

Type a number and press Enter. CalcForth answers `ok` and seems to do nothing else, but it has put the number on the *stack*, a pile of numbers that every word can use. The word `.` (pronounced "dot") takes the top number off the stack and prints it:

```forth
42 .          \ → 42
```

Arithmetic works the same way. Put the numbers on the stack first, then name the operation:

```forth
2 3 + .       \ → 5
10 4 - .      \ → 6
6 7 * .       \ → 42
20 4 / .      \ → 5
```

This order, numbers first and operator after, is called *postfix* or *reverse Polish* notation. It needs no brackets and no rules about precedence, as you will see in Chapter 2.

You can put several things on one line. CalcForth works through them from left to right:

```forth
1 . 2 . 3 .   \ → 1 2 3
```

### Everything is a word

Forth reads what you type as a series of *words* separated by spaces. Each one is either a number or the name of a word in the *dictionary*. `.`, `+` and `*` are words, and so is everything else you will meet.

Spaces matter, because they are the only thing that separates words. `2 3+` is not two numbers and a plus sign; it is the number 2 and a word called `3+`, which does not exist.

`WORDS` lists every word in the dictionary, newest first. There are more than six hundred, so it scrolls past quickly. `APROPOS` lists only the words whose names contain some text:

```forth
APROPOS CIRCLE    \ → FILL-CIRCLE CIRCLE
```

`HELP` prints a short tour of the most useful words.

### When things go wrong

A mistake never harms the PicoCalc. CalcForth prints what went wrong, in red on the screen, and empties the stack so you can start again:

```forth
HELLO             \ → HELLO ? undefined word
.                 \ → stack underflow
```

The first line names a word that does not exist. The second asks `.` to print a number when the stack is empty.

### The line editor

You can correct a line before pressing Enter. The arrow keys move along it, Backspace deletes, and anything you type is inserted at the cursor.

- **Up and Down** bring back lines you typed earlier, so you can run them again or fix them.
- **Tab** completes a word name: type `APRO` and press Tab to get `APROPOS`. Press Tab again for the next word that starts the same way.
- **Esc** clears the line.

### Printing text

`.(` prints the text that follows it, up to a closing bracket. `CR` starts a new line, and `PAGE` clears the screen:

```forth
.( Hello, PicoCalc!)     \ → Hello, PicoCalc!
CR .( Line one) CR .( Line two)
```

The space after `.(` separates the word from its text, so it is not printed.

### Stopping a program

Some programs run until you stop them. This line defines a word that counts for ever, and then runs it:

```forth
\ Runs until you press Brk
: COUNTING ( -- ) 0 BEGIN DUP . 1+ AGAIN ;  COUNTING
```

Numbers pour up the screen until you press Brk (Shift+Esc) or Ctrl-C. Then CalcForth stops the program and prints `user interrupt`. Chapter 4 explains the colon, and Chapter 6 explains `BEGIN` and `AGAIN`.

### The status line

The top line of the screen is the *status line*. On the left it shows the number base (`DEC` for decimal), the number of items on the stack in brackets, and the top three of them. On the right it shows the time, once the clock has been set, and the battery level.

Try `1 2 3` and watch the status line change to `DEC [3] 1 2 3`. Then type `. . .` to print and remove them again.

### Exercises

1. Use Forth to work out (17 + 25) × 3.
2. What does `5 2 - .` print? Why is it not -3?
3. Find every word whose name contains `FILE`.

## 2. The stack

Every Forth word takes the numbers it needs from the stack and leaves its results there. Almost everything else in the language follows from that one idea, so this chapter takes a close look at it.

### Last in, first out

Think of the stack as a pile of plates. You can put a plate on top or take the top one off, and the last plate you put on is the first to come off.

`.S` shows the whole stack without changing it. The number in angle brackets is how many items there are, and the top of the stack is on the right:

```forth
1 2 3 .S          \ → <3> 1 2 3
. . .             \ → 3 2 1
.S                \ → <0>
```

The three numbers were printed in reverse order because `.` always takes the top one.

The status line shows the depth and the top three items at every prompt, so most of the time you can see the stack without asking. Use `.S` when there are more than three items. The stack has room for 512 numbers, and CalcForth stops with `stack overflow` if a program tries to push more.

### Postfix without brackets

Each arithmetic word takes the top two numbers and pushes the answer, so the order of the words is the order of the calculation. Brackets are never needed. Here is (2 + 3) × 4:

```forth
2 3 + 4 * .       \ → 20
```

And here is 2 + 3 × 4, where the multiplication comes first:

```forth
2 3 4 * + .       \ → 14
```

To turn a formula into Forth, start with the innermost brackets and work outwards, writing each operation after the two things it combines. (10 − 4) ÷ (1 + 2) becomes `10 4 -`, then `1 2 +`, then `/`:

```forth
10 4 - 1 2 + / .  \ → 2
```

For `-` and `/` the order matters: `a b -` means a − b. The number that went on first is the one on the left of the operator, just as in the formula.

### Stack comments

Forth programmers describe what a word does to the stack with a *stack comment*: the items it takes, two dashes, and the items it leaves, with the top on the right. The stack comment for `+` is `( n1 n2 -- n3 )`.

The letters say what kind of item each one is:

| Name | Meaning |
|---|---|
| `n` | a signed number |
| `u` | an unsigned number |
| `x` | any single item |
| `flag` | true or false (Chapter 5) |
| `c` or `char` | a character code |
| `addr` | an address in memory (Chapter 7) |
| `d` | a double number (Chapter 3) |

The parenthesis is a real Forth word: `(` skips everything up to the next `)`, so a stack comment can be typed anywhere and does nothing. Chapter 4 puts one at the start of every definition.

### Rearranging the stack

Often the numbers a word needs are on the stack but in the wrong order, or one of them is needed twice. These words rearrange the top few items:

| Word | Stack | Before → after |
|---|---|---|
| `DUP` | ( x -- x x ) | 1 2 → 1 2 2 |
| `DROP` | ( x -- ) | 1 2 → 1 |
| `SWAP` | ( x1 x2 -- x2 x1 ) | 1 2 → 2 1 |
| `OVER` | ( x1 x2 -- x1 x2 x1 ) | 1 2 → 1 2 1 |
| `ROT` | ( x1 x2 x3 -- x2 x3 x1 ) | 1 2 3 → 2 3 1 |
| `-ROT` | ( x1 x2 x3 -- x3 x1 x2 ) | 1 2 3 → 3 1 2 |
| `NIP` | ( x1 x2 -- x2 ) | 1 2 → 2 |
| `TUCK` | ( x1 x2 -- x2 x1 x2 ) | 1 2 → 2 1 2 |

`ROT` pulls the third item up to the top, and `-ROT` pushes the top item down to third place. `-ROT` is not in the standard, but most Forths have it.

Try them with `.S`. `ABORT` empties the stack between tries:

```forth
1 2 SWAP .S       \ → <2> 2 1
ABORT
1 2 3 ROT .S      \ → <3> 2 3 1
ABORT
1 2 TUCK .S       \ → <3> 2 1 2
ABORT
```

`DUP` is the one you will use most. It keeps a copy of a number that is about to be used up:

```forth
5 DUP * .         \ → 25
```

### Following the stack

Working out a sum of squares, a² + b², shows how these words fit together. With 3 and 4 on the stack:

```forth
3 4 DUP * SWAP DUP * + .   \ → 25
```

Here is the stack after each word:

| Word | Stack |
|---|---|
| `3 4` | 3 4 |
| `DUP` | 3 4 4 |
| `*` | 3 16 |
| `SWAP` | 16 3 |
| `DUP` | 16 3 3 |
| `*` | 16 9 |
| `+` | 25 |

Tracing a line like this on paper, one word at a time, is the quickest way to find a stack mistake. Experienced Forth programmers still do it.

### Two at a time

Some things come in pairs, such as the x and y of a point on the screen, or the two halves of a double number. These words treat the top two items as one:

| Word | Stack |
|---|---|
| `2DUP` | ( x1 x2 -- x1 x2 x1 x2 ) |
| `2DROP` | ( x1 x2 -- ) |
| `2SWAP` | ( x1 x2 x3 x4 -- x3 x4 x1 x2 ) |
| `2OVER` | ( x1 x2 x3 x4 -- x1 x2 x3 x4 x1 x2 ) |

For a rectangle 3 wide and 4 high, this prints the area and then the sum of the two sides:

```forth
3 4 2DUP * . + .  \ → 12 7
```

### Reaching deeper

`DEPTH` pushes the number of items on the stack. `PICK` copies an item from further down: `0 PICK` is the same as `DUP`, `1 PICK` the same as `OVER`, and so on. `ROLL` moves an item to the top instead of copying it, so `2 ROLL` is `ROT`.

```forth
10 20 30 DEPTH .  \ → 3
2 PICK .S         \ → <4> 10 20 30 10
ABORT
```

Use `PICK` and `ROLL` sparingly. A word that has to reach four items down is usually doing too much, and Chapter 4 shows how to split it into smaller words. Chapter 11 shows another way, local variables.

### Exercises

1. Write (4 + 5) × (6 − 2) in Forth.
2. What does `1 2 3 ROT ROT .S` show? Which single word does the same as `ROT ROT`?
3. Without using `2DUP`, turn `a b` into `a b a b`.
4. Find words that turn `1 2 3` into `3 2 1`.
5. With a number x on the stack, work out x² + x. Try it with 5.

## 3. Arithmetic

The numbers you have used so far are whole numbers, or *integers*. Floating point arrives in Chapter 10, but you will need it less often than you might think. Integer arithmetic is fast and exact, and Forth programmers have a long tradition of doing without fractions by scaling numbers cleverly. This chapter shows how.

### The basic operators

| Word | Stack | Meaning |
|---|---|---|
| `+` `-` `*` | ( n1 n2 -- n3 ) | add, subtract, multiply |
| `/` | ( n1 n2 -- n3 ) | divide, dropping any remainder |
| `MOD` | ( n1 n2 -- n3 ) | the remainder |
| `/MOD` | ( n1 n2 -- rem quot ) | both |
| `NEGATE` | ( n -- -n ) | change the sign |
| `ABS` | ( n -- u ) | drop the sign |
| `MAX` `MIN` | ( n1 n2 -- n3 ) | the larger, the smaller |
| `1+` `1-` | ( n -- n' ) | add or subtract one |
| `2*` `2/` | ( n -- n' ) | double, halve |

```forth
7 2 / .           \ → 3
7 2 MOD .         \ → 1
7 2 /MOD . .      \ → 3 1
-5 ABS .          \ → 5
3 8 MAX .         \ → 8
10 1+ .           \ → 11
```

`/MOD` leaves the quotient on top, so the first `.` prints it.

### Division and negative numbers

When a division has a negative answer, `/` rounds towards zero, the way most calculators and the C language do:

```forth
-7 2 / .          \ → -3
-7 2 MOD .        \ → -1
```

The other common choice, *floored* division, rounds down to −4 and leaves a remainder of 1. The standard lets each Forth system pick one for `/`, so for portable programs it provides a word for each: `SM/REM` rounds towards zero and `FM/MOD` rounds down. Both start with a double number (more about those below), which `S>D` makes from a single one:

```forth
-7 S>D 2 FM/MOD . .   \ → -4 1
```

Floored division is the one you want for anything that wraps round, such as days of the week. Three days before day 1 (Monday, counting Sunday as 0) is day 5, Friday:

```forth
1 3 - S>D 7 FM/MOD DROP .   \ → 5
```

`DROP` throws away the quotient and leaves the remainder.

### Scaling with */

`*/` ( n1 n2 n3 -- n4 ) multiplies n1 by n2, then divides by n3. The product in the middle is kept as a 64-bit number, so it cannot overflow even when the final answer is small. It is the word for percentages and fractions. Here is 15% of 2000:

```forth
2000 15 100 */ .  \ → 300
```

Doing the same with `*` and then `/` can go badly wrong when the numbers are large, because the product is too big for a single cell:

```forth
100000 30000 * 60000 / .    \ → -21582
100000 30000 60000 */ .     \ → 50000
```

`*/` also lets you multiply by a constant that is not a whole number, by writing it as a fraction. 355/113 is π to six decimal places, so the area of a circle with a radius of 10 is:

```forth
10 DUP * 355 113 */ .   \ → 314
```

Other handy fractions are 19601/13860 for √2 and 28667/10546 for *e*. `*/MOD` does the same as `*/` but leaves the remainder below the quotient.

### How big a number?

On the PicoCalc a cell is 32 bits wide, so a single number runs from −2147483648 to 2147483647. Going past the end wraps round to the other end, without any warning:

```forth
2147483647 1+ .   \ → -2147483648
```

The same 32 bits can also be read as an *unsigned* number, from 0 to 4294967295. `U.` prints a number that way:

```forth
-1 U.             \ → 4294967295
```

Nothing in the cell says which kind of number it holds. It is up to the program to use `U.` for unsigned numbers, and `.` for signed ones.

### Double numbers

When 32 bits are not enough, use a *double number*, which takes two cells and holds numbers up to about 9.2 × 10¹⁸. Type one with a full stop at the end, and print it with `D.`:

```forth
1234567890123. D.     \ → 1234567890123
```

A double number takes two places on the stack, with the high half on top, so the status line shows it as two separate numbers.

| Word | Stack | Meaning |
|---|---|---|
| `D+` `D-` | ( d1 d2 -- d3 ) | add, subtract |
| `DNEGATE` `DABS` | ( d -- d' ) | change or drop the sign |
| `D.` `D.R` | ( d -- ) ( d width -- ) | print |
| `M*` | ( n1 n2 -- d ) | multiply two singles to get a double |
| `M+` | ( d n -- d' ) | add a single to a double |
| `M*/` | ( d n1 n2 -- d' ) | scale a double by n1/n2 |
| `S>D` | ( n -- d ) | single to double |
| `D>S` | ( d -- n ) | double to single, if it fits |

`M*` is the safe way to multiply large numbers. There are 31,536,000,000 milliseconds in a year, too many for one cell:

```forth
365 86400000 M* D.    \ → 31536000000
5. 7. D+ D.           \ → 12
```

### Number bases

The variable `BASE` holds the number base used for typing and printing numbers. `DECIMAL`, `HEX`, `BINARY` and `OCTAL` set it, and the status line shows it as `DEC`, `HEX`, `BIN` or `OCT`.

```forth
255 HEX . DECIMAL     \ → FF
```

After `HEX`, every number you type and every number printed is hexadecimal until you type `DECIMAL`. Be careful with words made only of the letters A to F: in hex, a mistyped word such as `FADE` is taken as a number instead of giving an error.

A prefix sets the base for one number without changing `BASE`:

```forth
$FF .             \ → 255
%1010 .           \ → 10
0x1F .            \ → 31
#99 .             \ → 99
'A' .             \ → 65
```

`$` and `0x` mean hex, `%` binary and `#` decimal. A character in single quotes gives its character code.

To print one number in another base, use `H.`, `BIN.` or `DEC.`. They leave `BASE` alone:

```forth
1000 H.           \ → 3E8
1000 BIN.         \ → 1111101000
```

Any base from 2 to 36 works. In base 36 every letter is a digit, so ZZ is 35 × 36 + 35:

```forth
36 BASE ! ZZ DECIMAL .   \ → 1295
```

`BASE !` stores a number in `BASE`; Chapter 7 explains `!`. The status line shows an unusual base like this one as `B36`.

### Bits

These words work on the 32 bits of a cell one by one:

| Word | Stack | Meaning |
|---|---|---|
| `AND` `OR` `XOR` | ( x1 x2 -- x3 ) | bitwise and, or, exclusive or |
| `INVERT` | ( x -- x' ) | flip every bit |
| `LSHIFT` `RSHIFT` | ( x u -- x' ) | shift left or right by u bits |

```forth
%1100 %1010 AND BIN.  \ → 1000
%1100 %1010 OR BIN.   \ → 1110
%1100 %1010 XOR BIN.  \ → 110
1 4 LSHIFT .          \ → 16
```

`2*` and `2/` are one-bit shifts. `2/` keeps the sign, so `-8 2/` is −4, while `RSHIFT` fills with zero bits.

Shifts and `OR` are how values are packed into one number. The PicoCalc's screen uses 16-bit colours with 5 bits of red at the top, 6 of green in the middle and 5 of blue at the bottom. Full red, green and blue make white:

```forth
31 11 LSHIFT  63 5 LSHIFT OR  31 OR H.   \ → FFFF
```

Chapter 15 has a word, `RGB`, that does this for you.

### Printing in columns

`.R` ( n width -- ) prints a number right-aligned in a field of the given width, which makes tables line up. `U.R` and `D.R` do the same for unsigned and double numbers.

```forth
.( [) 42 6 .R .( ])   \ → [    42]
```

### Exercises

1. Convert 100 °F to Celsius. The formula is (F − 32) × 5 ÷ 9.
2. What is 1000 in hexadecimal and in binary?
3. Use 355/113 to find the circumference of a circle 250 mm across.
4. Why does `-7 2 /` give −3? Which word would give −4?
5. How many seconds are there in 100 years of 365 days?

## 4. Defining words

Programming in Forth means adding new words to the dictionary. A word you define works exactly like a built-in one, and becomes a building block for the next word. By the end of a program, the last few words read almost like a description of what the program does.

### Your first definition

```forth
: CUBE ( n -- n*n*n ) DUP DUP * * ;
5 CUBE .          \ → 125
```

The colon starts a definition, and the word after it is the new word's name. The rest, up to the semicolon, is what `CUBE` will do when it runs. The stack comment straight after the name is not required, but it is a habit worth having from the start: it tells the reader, and you a week later, what the word expects and what it leaves.

### Interpreting and compiling

Normally CalcForth *interprets*: it runs each word as soon as it reads it. The colon switches it to *compiling*. From then on, words are not run but added to the new definition, and so are numbers. The semicolon finishes the definition and switches back.

While a definition is open, the status line says `COMPILE` and the prompt says `compiled` instead of `ok`. That means a definition can run over several lines, which makes longer words easier to read:

```forth
: SUM-OF-SQUARES ( a b -- n )
   DUP *          \ square b
   SWAP DUP *     \ square a
   + ;
3 4 SUM-OF-SQUARES .   \ → 25
```

The backslash starts a comment that runs to the end of the line, and works inside definitions as well as outside them. The parenthesis comment from Chapter 2 works in both places too.

Each word the interpreter reads goes through the same few questions:

1. **Is it a word in the dictionary?** Interpreting, CalcForth runs it; compiling, it adds it to the new definition, unless the word is *immediate*.
2. **If not, is it a number?** Interpreting, the number goes on the stack; compiling, it goes into the definition, to be put on the stack when the word runs. A number with an `E` in it, such as `2E0`, goes on the floating-point stack instead (Chapter 10).
3. **If it is neither**, CalcForth stops with a message that names it, such as `FOO ? undefined word`.

*Immediate* words are the exception that makes Forth extensible. They run even while compiling, which is how `;` manages to end a definition, and how the words in the next chapter build decisions and loops. Chapter 9 shows how to write your own.

### Printing from a word

`.(` prints its text at once, as the line is read, even in the middle of a definition. To print text when a word runs, use `."` instead. It compiles the text into the word:

```forth
: GREET ( -- ) ." Hello from the PicoCalc!" ;
GREET             \ → Hello from the PicoCalc!
```

As with `.(`, the space after `."` is not part of the text, and the text ends at the closing double quote.

### Building on your own words

Each new word can use the ones before it. These convert days, hours and minutes into seconds:

```forth
: MINUTES ( n -- seconds ) 60 * ;
: HOURS ( n -- seconds ) 60 * MINUTES ;
: DAYS ( n -- seconds ) 24 * HOURS ;
2 DAYS 3 HOURS + .   \ → 183600
```

Notice how the last line reads: two days and three hours, added up. Good Forth words make the code that uses them read naturally.

A word that prints usually has a name starting with a dot. This one shows a number of seconds as hours and minutes:

```forth
: .HM ( seconds -- ) 60 / 60 /MOD . ." h " . ." min" ;
9000 .HM          \ → 2 h 30 min
```

### Keep words short

Forth programmers call splitting a problem into small words *factoring*, after the way a number is split into its factors. Most good Forth words are one or two lines long, and each does one job that its name describes. That has practical benefits:

- **Each word can be tested on its own**, at the prompt, before anything is built on it. Put some numbers on the stack, run the word, and check what it leaves.
- **Short words are easy to get right.** A word that needs only two or three stack items rarely needs `PICK` or `ROT`.
- **Repeated code disappears.** If the same few words appear twice, they become a new word with a name.

When a definition grows long, or you find yourself juggling four items on the stack, look for a piece of it that you can name.

### Looking inside: SEE

`SEE` shows a definition, rebuilt from what was compiled:

```forth
SEE CUBE          \ → : CUBE DUP DUP * * ;
```

Comments are not compiled, so they do not appear. Many of CalcForth's own words are written in Forth and `SEE` shows them too. For words written in C, it says so instead:

```forth
SEE DUP           \ → DUP is a primitive
```

### Changing a definition

Defining a word that already exists adds a new word with the same name. From then on the new one is found, but words compiled earlier keep using the old one:

```forth
: GREETING ( -- ) ." Hello" ;
: TWICE ( -- ) GREETING GREETING ;
: GREETING ( -- ) ." Hi" ;
TWICE             \ → HelloHello
GREETING          \ → Hi
```

To fix a mistake in a word, define it again and then re-enter every word that uses it. Chapter 13 shows the easy way to do this, by keeping programs in files and loading them again.

### Clearing up: MARKER

`MARKER` makes a word that removes itself and every word defined after it. Type one before trying things out, and use it to tidy up afterwards:

```forth
MARKER -SCRATCH
: TEMP ( -- n ) 1 2 + ;
TEMP .            \ → 3
-SCRATCH
TEMP              \ → TEMP ? undefined word
```

`FORGET name` does the same thing for `name` and everything after it, but `MARKER` is the standard way.

### The return stack

Forth has a second stack, the *return stack*. When a word calls another, the address to come back to is kept there. A word can also borrow it to keep a number out of the way for a moment:

| Word | Stack | Meaning |
|---|---|---|
| `>R` | ( x -- ) ( R: -- x ) | move a number to the return stack |
| `R>` | ( -- x ) ( R: x -- ) | move it back |
| `R@` | ( -- x ) ( R: x -- x ) | copy it back |

Here `n` is needed twice, but it is underneath the two numbers it has to multiply, so it waits on the return stack:

```forth
: SCALE2 ( x y n -- x*n y*n ) >R R@ * SWAP R> * SWAP ;
3 4 10 SCALE2 .S  \ → <2> 30 40
ABORT
```

There are two rules. Use these words only inside definitions, and take off everything you put on before the word ends. A word that leaves an extra number on the return stack would make `;` return to the wrong place, so CalcForth checks, and stops the program instead:

```forth
: OOPS ( n -- ) >R ;
5 OOPS            \ → return stack imbalance
```

### Names

A name can be up to 63 characters long and can use any characters except spaces. Upper and lower case are the same, so `cube`, `Cube` and `CUBE` all find the same word. This book writes words in capitals so that they stand out from the text around them.

Some naming habits are shared by almost every Forth programmer:

| Pattern | Meaning | Examples |
|---|---|---|
| starts with `.` | prints something | `.S` `.HM` `.WIFI` |
| ends with `?` | leaves a flag | `KEY?` `WIFI?` |
| ends with `@` or `!` | fetches or stores | `PIN@` `PIN!` |
| `>` in the middle | converts | `S>D` `DEG>RAD` |
| starts with `2` | works on pairs | `2DUP` `2DROP` |

### Where your words go

Your definitions live in the PicoCalc's memory and are lost when it is switched off. That is fine for trying things out. For anything you want to keep, Chapter 13 shows how to write programs in files on the SD card, with the built-in editor, and how to load them automatically at start-up.

### Exercises

1. Define `AVERAGE ( a b -- avg )` and try it on 7 and 9.
2. Define `F>C ( fahrenheit -- celsius )` with the formula from Chapter 3, and test it with 212.
3. Define `WEEKS ( n -- seconds )` using `DAYS`.
4. Define `.HMS ( seconds -- )` so that `3725 .HMS` prints `1 h 2 min 5 s`.
5. Redefine `MINUTES` as `100 *`. Does `2 HOURS .` print something different now? Why?

## 5. Decisions

A program that always does the same thing is not much use. This chapter shows how a word tests a condition and chooses what to do.

### True and false

A comparison leaves a *flag* on the stack: −1 for true and 0 for false.

```forth
3 4 < .           \ → -1
3 4 > .           \ → 0
5 5 = .           \ → -1
0 0= .            \ → -1
```

| Word | Stack | True when |
|---|---|---|
| `=` `<>` | ( n1 n2 -- flag ) | equal, not equal |
| `<` `>` | ( n1 n2 -- flag ) | n1 is less, greater |
| `<=` `>=` | ( n1 n2 -- flag ) | less or equal, greater or equal |
| `0=` `0<>` | ( n -- flag ) | zero, not zero |
| `0<` `0>` | ( n -- flag ) | negative, positive |
| `U<` `U>` | ( u1 u2 -- flag ) | the same, for unsigned numbers |
| `WITHIN` | ( n lo hi -- flag ) | lo ≤ n < hi |

`<=` and `>=` are CalcForth extras; in other Forths, write `> 0=` and `< 0=`. Note that `WITHIN` includes the low end of the range but not the high end:

```forth
15 13 20 WITHIN . \ → -1
20 13 20 WITHIN . \ → 0
```

True is −1 because −1 has all 32 bits set. That makes `AND`, `OR` and `INVERT` work on flags as well as on bits. `TRUE` and `FALSE` are constants for the two values.

### IF and THEN

`IF` takes a flag off the stack. If it is true, the words between `IF` and `THEN` run; if it is false, they are skipped:

```forth
: CHECK-TEMP ( celsius -- ) 0 <= IF ." Freezing!" THEN ;
-5 CHECK-TEMP     \ → Freezing!
20 CHECK-TEMP     \ prints nothing
```

In Forth, `THEN` marks the end of the condition. Read `IF ... THEN` as "if so, do this, and then carry on".

### ELSE

`ELSE` adds words to run when the flag is false:

```forth
: .PARITY ( n -- ) 2 MOD IF ." odd" ELSE ." even" THEN ;
7 .PARITY         \ → odd
10 .PARITY        \ → even
```

`IF` treats any number other than zero as true, so `2 MOD` can go straight into `IF` without a comparison. The remainder is 1 for odd numbers (−1 for negative ones) and 0 for even ones.

### Only in definitions

`IF`, `ELSE` and `THEN` work only inside a definition, because they compile jumps into the word. At the prompt they give an error:

```forth
1 IF ." yes" THEN \ → IF ? interpreting a compile-only word
```

To try a decision, put it in a small word. Chapter 12 shows `[IF]`, `[ELSE]` and `[THEN]`, which do work at the prompt.

### Combining conditions

`AND` is true when both flags are, and `OR` when either is. Here 0 is Sunday and 6 is Saturday:

```forth
: WEEKEND? ( day -- flag ) DUP 0= SWAP 6 = OR ;
6 WEEKEND? .      \ → -1
3 WEEKEND? .      \ → 0
```

To reverse a flag, use `0=`. `INVERT` works for −1 and 0, but not for other true values: `5 INVERT` is −6, which is still true.

### Nesting

An `IF` can go inside another one, as long as each has its own `THEN`. Indenting the inner one makes the structure easier to follow:

```forth
: .SIGN ( n -- )
   DUP 0< IF DROP ." negative" ELSE
      0= IF ." zero" ELSE ." positive" THEN
   THEN ;
-5 .SIGN          \ → negative
0 .SIGN           \ → zero
42 .SIGN          \ → positive
```

### CASE

When a number has to be compared with a list of values, `CASE` is easier to read than nested `IF`s:

```forth
: .DAY ( n -- )
   CASE
     0 OF ." Sunday" ENDOF
     1 OF ." Monday" ENDOF
     2 OF ." Tuesday" ENDOF
     3 OF ." Wednesday" ENDOF
     4 OF ." Thursday" ENDOF
     5 OF ." Friday" ENDOF
     6 OF ." Saturday" ENDOF
     ." day " DUP .
   ENDCASE ;
3 .DAY            \ → Wednesday
9 .DAY            \ → day 9
```

Each `OF` compares the number with the value before it. If they match, it drops both, runs the words up to `ENDOF`, and jumps past `ENDCASE`. If none match, the words after the last `ENDOF` run, with the number still on the stack. `ENDCASE` drops it, so a default that wants to use the number needs a `DUP` first, as here.

### Leaving early

`EXIT` leaves the current word at once. A chain of tests that each exit when they succeed is often clearer than `ELSE`s nested three deep:

```forth
: .GRADE ( score -- )
   DUP 90 >= IF DROP ." A" EXIT THEN
   DUP 80 >= IF DROP ." B" EXIT THEN
   DUP 70 >= IF DROP ." C" EXIT THEN
   DROP ." Try again" ;
85 .GRADE         \ → B
55 .GRADE         \ → Try again
```

### ?DUP

`?DUP` duplicates the top number only if it is not zero. It saves a `DROP` when a number is used only if it is non-zero:

```forth
: .IF-ANY ( n -- ) ?DUP IF . ELSE ." none" THEN ;
5 .IF-ANY         \ → 5
0 .IF-ANY         \ → none
```

### Flags are numbers

Because true is −1, a flag can choose a number without an `IF` at all: `n flag AND` is n when the flag is true and 0 when it is false. A score over 100 earns a bonus of 50:

```forth
: BONUS ( score -- points ) 100 > 50 AND ;
150 BONUS .       \ → 50
80 BONUS .        \ → 0
```

And `NEGATE` turns a flag into 1 or 0, ready to add to a count.

`MAX` and `MIN` are decisions you do not have to write yourself. To keep a number between two limits, CalcForth has `CLAMP` ( n lo hi -- n' ):

```forth
150 0 100 CLAMP . \ → 100
```

### Exercises

1. Define `.BIGGER ( a b -- )` that prints the larger of two numbers, using `IF` instead of `MAX`.
2. Define `LEAP? ( year -- flag )`. A year is a leap year if it divides by 4, except that years divisible by 100 must also divide by 400. Test it with 1900, 2000 and 2024.
3. Define `.SIZE ( n -- )` that prints `small` for numbers under 10, `medium` under 100 and `large` otherwise.
4. Define `DAYS-IN ( month -- n )` with `CASE`, giving the number of days in months 1 to 12 of a year that is not a leap year.
5. Without `IF`, define `SGN ( n -- -1|0|1 )`, which gives −1 for negative numbers, 0 for zero and 1 for positive numbers.

## 6. Loops

Computers are good at doing things over and over. Forth has two kinds of loop: *counted* loops, which run a known number of times, and *indefinite* loops, which run until something happens. Like `IF`, they work only inside definitions.

### DO and LOOP

`DO` takes two numbers, a *limit* and a *start*, and runs the words up to `LOOP` once for each number from the start up to one less than the limit. Inside the loop, `I` pushes the current number, the *loop index*:

```forth
: COUNT-UP ( -- ) 10 0 DO I . LOOP ;
COUNT-UP          \ → 0 1 2 3 4 5 6 7 8 9
```

The limit comes first, which can look backwards. Read `10 0 DO` as "up to 10, starting from 0". The loop never reaches the limit. To count from 1 to n, use n + 1 as the limit:

```forth
: SQUARES ( n -- ) 1+ 1 DO I DUP * . LOOP ;
5 SQUARES         \ → 1 4 9 16 25
```

### ?DO for loops that may not run

`DO` always runs its loop at least once. If the start and the limit are equal, it carries on until the count wraps all the way round, which takes billions of steps. `?DO` checks first and skips the loop entirely when there is nothing to do:

```forth
: STARS ( n -- ) 0 ?DO ." *" LOOP ;
5 STARS           \ → *****
0 STARS           \ prints nothing
```

Use `?DO` whenever the count comes from somewhere else and might be zero.

### Steps other than one

`+LOOP` takes the step from the stack, so a loop can count in twos, or fives, or backwards:

```forth
: EVENS ( -- ) 11 0 DO I . 2 +LOOP ;
EVENS             \ → 0 2 4 6 8 10
: COUNTDOWN ( -- ) 0 10 DO I . -1 +LOOP ;
COUNTDOWN         \ → 10 9 8 7 6 5 4 3 2 1 0
```

Counting down, the loop includes the limit. The rule is that `+LOOP` stops when the index crosses the boundary between the limit and the number just below it. That boundary is crossed after 0 when counting down to 0, but before 10 when counting up to 10.

### Loops inside loops

A loop can contain another loop. Inside the inner loop, `I` is the inner index and `J` the outer one. This prints a multiplication table, using `.R` from Chapter 3 to line up the columns:

```forth
: TABLE ( -- ) 6 1 DO CR 6 1 DO I J * 4 .R LOOP LOOP ;
TABLE
```

```
   1   2   3   4   5
   2   4   6   8  10
   3   6   9  12  15
   4   8  12  16  20
   5  10  15  20  25
```

A word with a loop can be called from inside another loop, and its own `I` refers to its own loop. `STARS` works happily inside this one:

```forth
: TRIANGLE ( n -- ) 1+ 1 DO CR I STARS LOOP ;
4 TRIANGLE
```

```
*
**
***
****
```

CalcForth also has `K`, the index of a third loop out, but needing it is a sign that a word should be split up.

### Leaving a loop early

`LEAVE` ends a counted loop at once and carries on after `LOOP`:

```forth
: UP-TO-5 ( -- ) 100 0 DO I . I 5 = IF LEAVE THEN LOOP ;
UP-TO-5           \ → 0 1 2 3 4 5
```

To leave the whole word from inside a loop, `EXIT` is not enough by itself, because the loop keeps its index and limit on the return stack. `UNLOOP` removes them first:

```forth
: SMALLEST-FACTOR ( n -- d )
   DUP 2 ?DO DUP I MOD 0= IF DROP I UNLOOP EXIT THEN LOOP ;
91 SMALLEST-FACTOR .   \ → 7
97 SMALLEST-FACTOR .   \ → 97
```

The loop tries each number from 2 upwards and leaves as soon as one divides n. If none does, the loop ends normally and leaves n itself, which is then prime.

### BEGIN and UNTIL

An indefinite loop starts with `BEGIN`. `UNTIL` takes a flag and goes back to `BEGIN` if it is false, so the loop runs until the flag is true. This adds up the digits of a number, dividing by 10 each time round until nothing is left:

```forth
: DIGIT-SUM ( n -- sum )
   0 SWAP                    \ sum n
   BEGIN 10 /MOD >R + R> ?DUP 0= UNTIL ;
1234 DIGIT-SUM .  \ → 10
```

### BEGIN, WHILE and REPEAT

`WHILE` makes the test in the middle of the loop instead of at the end. If its flag is false, the loop ends and the program carries on after `REPEAT`; if it is true, the words up to `REPEAT` run and the loop goes back to `BEGIN`. Euclid's method for the greatest common divisor repeats until the remainder is zero:

```forth
: GCD ( a b -- n ) BEGIN ?DUP WHILE TUCK MOD REPEAT ;
48 18 GCD .       \ → 6
```

Another favourite, the Collatz sequence: halve an even number, triple an odd one and add 1, and stop at 1. Nobody has proved that it always gets there:

```forth
: COLLATZ ( n -- )
   BEGIN DUP . DUP 1 > WHILE
      DUP 2 MOD IF 3 * 1+ ELSE 2/ THEN
   REPEAT DROP ;
6 COLLATZ         \ → 6 3 10 5 16 8 4 2 1
```

### BEGIN and AGAIN

`BEGIN ... AGAIN` loops for ever. It is the shape of a program's main loop, which reads the keyboard, updates the screen and goes round again. A real main loop leaves with `EXIT` when a certain key is pressed (Chapter 16 shows how). This one stops only when you press Brk:

```forth
\ Runs until you press Brk
: FOREVER ( -- ) 0 BEGIN DUP . 1+ AGAIN ;
FOREVER
```

### Words that call themselves

A word cannot use its own name until its definition is finished, so to call itself it uses `RECURSE`. The factorial of n is n times the factorial of n − 1:

```forth
: FACT ( n -- n! ) DUP 1 > IF DUP 1- RECURSE * THEN ;
10 FACT .         \ → 3628800
```

Each call waits on the return stack until the calls inside it finish. CalcForth's return stack has room for about 500 calls at once, which is plenty for most recursive words. A word that recurses too deeply stops with `return stack overflow` instead of crashing.

### Exercises

1. Print the squares of the numbers from 1 to 10, then the cubes.
2. Write `SUM-TO ( n -- sum )` that adds up 1 + 2 + ... + n. What is the sum up to 100?
3. Write `POWER ( base exp -- n )`. What is 2 to the power 10?
4. Write `.DIVISORS ( n -- )` that prints every number that divides n. Try it on 28.
5. Write `PRIME? ( n -- flag )`, then use it to print the prime numbers below 50.
6. Write `FIB ( n -- f )` with `RECURSE`, where `0 FIB` is 0, `1 FIB` is 1, and every other value is the sum of the previous two. What is `20 FIB`?

## 7. Variables, constants and memory

The stack is the place for numbers that are being worked on right now. Numbers that have to last longer, such as a score, a setting or a table of results, live in memory. This chapter shows the words for naming memory and using it.

### Variables

`VARIABLE` makes a word that names one cell of memory. The variable's name pushes the *address* of that cell, and two words do the rest: `!` (store) puts a number there and `@` (fetch) gets it back.

```forth
VARIABLE SCORE
100 SCORE !
SCORE @ .         \ → 100
```

`+!` adds to the number in a variable, and `?` prints it:

```forth
25 SCORE +!
SCORE ?           \ → 125
```

| Word | Stack | Meaning |
|---|---|---|
| `!` | ( x addr -- ) | store x at addr |
| `@` | ( addr -- x ) | fetch the number at addr |
| `+!` | ( n addr -- ) | add n to the number at addr |
| `?` | ( addr -- ) | print the number at addr |

Read `SCORE @` as "score's value" and `100 SCORE !` as "store 100 in score". The order of `!` takes some getting used to: the number comes first, then the address it goes to.

CalcForth sets a new variable to zero, but the standard does not promise that, so a program that will run elsewhere should set its variables before using them.

### Constants

A number that never changes is better as a constant. Its name pushes the number itself, so there is no `@`:

```forth
6 CONSTANT SIDES
SIDES .           \ → 6
```

Constants make programs easier to read, and easier to change: if the board grows from 6 sides to 8, only one line changes.

### Values

A *value* is a cross between the two. Its name pushes its number, like a constant, but `TO` can change it:

```forth
3 VALUE LIVES
LIVES .           \ → 3
2 TO LIVES
LIVES .           \ → 2
```

CalcForth also has `+TO`, which adds to a value:

```forth
-1 +TO LIVES
LIVES .           \ → 1
```

Use a value for something read often and changed now and then, such as a setting, and a variable when the program needs the address, as the next sections do. `2VARIABLE`, `2CONSTANT` and `2VALUE` hold double numbers, and `2@` and `2!` fetch and store them.

### Memory is a row of bytes

The PicoCalc's memory is a long row of bytes, each with an address. A cell takes four of them, so the cells of a table are four addresses apart. `CELLS` converts a number of cells into a number of bytes, which keeps programs free of that 4:

```forth
1 CELLS .         \ → 4
10 CELLS .        \ → 40
```

New words are built in the *dictionary*, a large area of memory that fills up from the bottom. `HERE` gives the address of the next free byte, and `ALLOT` reserves bytes there. `UNUSED` tells you how many bytes are left, and `.FREE` reports on the dictionary and on the heap from Chapter 12. With a Pico 2 in the PicoCalc, the dictionary has 256 KB (192 KB on a Pico 2 W, whose networking needs memory of its own); with the original Pico it has 112 KB, which is still a great deal of Forth.

### Arrays

`CREATE` makes a word that pushes the address of the next free byte. Followed by `ALLOT`, it reserves room for a table, usually called an *array*:

```forth
CREATE TEMPS 7 CELLS ALLOT
```

`TEMPS` pushes the address of the first cell. Cell number n is n cells further on, so a small word gives the address of any cell:

```forth
: TEMP# ( n -- addr ) CELLS TEMPS + ;
18 0 TEMP# !  21 1 TEMP# !  19 2 TEMP# !
1 TEMP# @ .       \ → 21
```

The cells are numbered from 0, as almost everything in Forth is.

`,` (comma) stores a number at `HERE` and moves `HERE` on by a cell, so `CREATE` followed by commas builds a table that already holds numbers:

```forth
CREATE PRIMES 2 , 3 , 5 , 7 , 11 , 13 ,
3 CELLS PRIMES + @ .    \ → 7
```

A loop walks through an array. This adds up the six primes:

```forth
: SUM-CELLS ( addr n -- sum ) 0 SWAP 0 ?DO OVER I CELLS + @ + LOOP NIP ;
PRIMES 6 SUM-CELLS .    \ → 41
```

`BUFFER:` is the standard shortcut for `CREATE` and `ALLOT`: `7 CELLS BUFFER: TEMPS` does the same as the line that made `TEMPS`.

### Bytes and characters

`C@` and `C!` fetch and store a single byte, and `C,` compiles one. They are for characters, as in the next chapter, and for tables of small numbers. Three more words work on whole areas of memory:

| Word | Stack | Meaning |
|---|---|---|
| `FILL` | ( addr u char -- ) | set u bytes to char |
| `ERASE` | ( addr u -- ) | set u bytes to zero |
| `MOVE` | ( addr1 addr2 u -- ) | copy u bytes from addr1 to addr2 |

```forth
CREATE STRIP 5 ALLOT
STRIP 5 '*' FILL
STRIP 2 + C@ .    \ → 42
```

42 is the character code of `*`.

On the original Pico (an RP2040), a cell must start at an address divisible by 4. `CREATE` and `VARIABLE` take care of that, but after compiling bytes with `C,` or reserving an odd number with `ALLOT`, use `ALIGN` before the next `,`. Otherwise reading that cell stops with `invalid memory address`.

### Looking at memory

`DUMP` ( addr u -- ) shows u bytes in hexadecimal, with the characters they stand for on the right. `PRIMES 12 DUMP` prints something like this (the addresses depend on what else is in memory):

```
20016A3C: 02 00 00 00 03 00 00 00 ........
20016A44: 05 00 00 00             ....
```

Each cell is stored with its lowest byte first.

### Example: rolling dice

Here is a program that rolls a die 600 times and counts how often each face comes up. `RND` ( n -- 0..n-1 ) is CalcForth's random number word.

```forth
CREATE COUNTS 6 CELLS ALLOT
: COUNT# ( face -- addr ) 1- CELLS COUNTS + ;
: ROLL-DIE ( -- face ) 6 RND 1+ ;
: ROLLS ( n -- )
   COUNTS 6 CELLS ERASE
   0 ?DO ROLL-DIE COUNT# 1 SWAP +! LOOP ;
: .COUNTS ( -- ) 7 1 DO CR I . ." : " I COUNT# @ . LOOP ;
600 ROLLS .COUNTS
```

Each face should come up about 100 times. The counts change from run to run; one run gave:

```
1 : 99
2 : 96
3 : 91
4 : 104
5 : 110
6 : 100
```

### Exercises

1. Make a variable `CLICKS` and two words: `CLICK ( -- )` adds one to it and `.CLICKS ( -- )` prints it.
2. Make an array of 10 cells and fill it with the squares of 0 to 9. Then print them.
3. Write `ARRAY-MAX ( addr n -- max )` that finds the largest of n cells. Test it on a table made with `CREATE DATA 5 , 12 , 3 , 99 , 42 ,`.
4. Write `SWAP-VARS ( addr1 addr2 -- )` that swaps the contents of two variables.
5. Make a value `BEST` and a word `RECORD ( score -- )` that replaces `BEST` only if the new score is higher.

## 8. Characters and strings

To a computer, text is just numbers: each character has a code, and a piece of text is a row of codes in memory. This chapter covers the words for single characters, then strings, and finally the neat way Forth formats numbers as text.

### Characters

`EMIT` ( char -- ) prints the character with a given code. `CHAR` gives the code of the first character of the next word, and the `'A'` form from Chapter 3 does the same in one go:

```forth
65 EMIT           \ → A
CHAR A .          \ → 65
'*' EMIT          \ → *
```

Inside a definition, use `[CHAR]` instead of `CHAR`, so that the code is worked out when the word is compiled. The quoted form works anywhere.

`BL` is the code for a space (32), `SPACE` prints one space, and `SPACES` ( n -- ) prints several.

`KEY` ( -- char ) waits for a key and leaves its code. Try this and press a key:

```forth
\ Waits for a key
KEY .
```

Chapter 16 covers the keyboard properly, including the arrow and function keys.

### Strings

A string is described by two numbers on the stack: the address of its first character and its length. Stack comments write the pair as `c-addr u`. `S"` makes a string and `TYPE` prints one:

```forth
S" Hello" TYPE    \ → Hello
S" Hello" NIP .   \ → 5
```

The space after `S"` is not part of the string, which ends at the next double quote. `S\"` is the same, but understands escapes such as `\n` for a new line, `\t` for a tab and `\"` for a double quote.

Inside a definition, `S"` compiles the string into the word, so it lasts as long as the word does. At the prompt, CalcForth keeps strings in four buffers that are used in turn, so the fifth string typed overwrites the first. This shows it happening:

```forth
S" one" S" two" S" three" S" four" S" five"
2DROP 2DROP 2DROP 2DROP TYPE   \ → fiv
```

The address left for `one` now holds `five`, and `TYPE` prints its first three letters. Copy a string somewhere safe if it has to last (see *Keeping a string* below).

### Working with strings

Because a string is just an address and a length, ordinary arithmetic does a lot of the work. `/STRING` ( c-addr u n -- c-addr' u' ) cuts n characters off the front:

```forth
S" Hello world" 6 /STRING TYPE   \ → world
```

| Word | Stack | Meaning |
|---|---|---|
| `TYPE` | ( c-addr u -- ) | print a string |
| `/STRING` | ( c-addr u n -- c-addr' u' ) | drop n characters from the front |
| `-TRAILING` | ( c-addr u -- c-addr u' ) | drop spaces from the end |
| `COMPARE` | ( c-addr1 u1 c-addr2 u2 -- n ) | 0 if equal, −1 or 1 to sort them |
| `SEARCH` | ( c-addr1 u1 c-addr2 u2 -- c-addr3 u3 flag ) | find string 2 in string 1 |
| `S=` `S=I` | ( c-addr1 u1 c-addr2 u2 -- flag ) | equal, or equal ignoring case |
| `UPPER` `LOWER` | ( c-addr u -- ) | change the case of a string in memory |

`COMPARE` puts strings in dictionary order, so it can sort them. `S=` and `S=I` are CalcForth's quicker ways to ask whether two strings are the same, and `UPPER` and `LOWER` are extras too.

```forth
S" apple" S" apricot" COMPARE .  \ → -1
S" ABC" S" abc" S=I .            \ → -1
```

`SEARCH` leaves the rest of the first string, starting where the second was found, and a flag:

```forth
S" The quick brown fox" S" brown" SEARCH . TYPE   \ → -1 brown fox
```

### Walking through a string

A loop over a string runs from its first address to its last. `BOUNDS` ( c-addr u -- c-addr+u c-addr ) turns a string into exactly the limit and start that `?DO` needs, and inside the loop `I C@` is the current character. This word checks whether a character is one of a set:

```forth
: IN? ( char c-addr u -- flag )
   BOUNDS ?DO DUP I C@ = IF DROP TRUE UNLOOP EXIT THEN LOOP DROP FALSE ;
: VOWEL? ( char -- flag ) S" aeiouAEIOU" IN? ;
'e' VOWEL? .      \ → -1
'x' VOWEL? .      \ → 0
```

And this one uses it to count the vowels in a string:

```forth
: VOWELS ( c-addr u -- n ) 0 -ROT BOUNDS ?DO I C@ VOWEL? IF 1+ THEN LOOP ;
S" Programming the PicoCalc" VOWELS .   \ → 7
```

`BOUNDS` is not in the standard, but most Forths have it. Elsewhere, `OVER + SWAP` does the same.

A string can be walked backwards too. This prints one reversed, by shortening it one character at a time and printing the character that falls off the end:

```forth
: .REVERSED ( c-addr u -- ) BEGIN DUP WHILE 1- 2DUP + C@ EMIT REPEAT 2DROP ;
S" stressed" .REVERSED   \ → desserts
```

### Keeping a string

To keep a string, copy it into memory of your own. The easiest way is as a *counted string*, where the first byte holds the length and the characters follow. CalcForth's `PLACE` ( c-addr u dest -- ) stores one, `+PLACE` adds to the end, and the standard `COUNT` ( c-addr -- c-addr+1 u ) turns a counted string back into an address and length:

```forth
CREATE NAME 64 ALLOT
S" Ada" NAME PLACE
S"  Lovelace" NAME +PLACE
NAME COUNT TYPE   \ → Ada Lovelace
```

A counted string holds at most 255 characters, because its length has to fit in one byte. Reserve one byte more than the longest string it will hold. For longer text, keep the length in a variable of its own and copy the characters with `MOVE`.

### Reading a line

`ACCEPT` ( c-addr +n1 -- +n2 ) reads a line from the keyboard into memory, with the same editing keys as the prompt, and leaves the number of characters typed. n1 is the most it will take:

```forth
\ Waits for you to type a line
CREATE ANSWER 40 ALLOT
: ASK ( -- ) ." What is your name? " ANSWER 40 ACCEPT  CR ." Hello, " ANSWER SWAP TYPE ." !" ;
ASK
```

### Formatting numbers

Forth builds the text of a number from the right, one digit at a time, in a buffer of its own. This is called *pictured numeric output*:

| Word | Stack | Meaning |
|---|---|---|
| `<#` | ( ud -- ud ) | start |
| `#` | ( ud -- ud' ) | add one digit |
| `#S` | ( ud -- 0 0 ) | add the remaining digits, at least one |
| `HOLD` | ( char -- ) | add a character |
| `SIGN` | ( n -- ) | add a minus sign if n is negative |
| `#>` | ( ud -- c-addr u ) | finish, leaving the text |

The words work on an unsigned double number, so start with `S>D` (or `0`) for a single one. Because the text grows to the left, the words appear in the opposite order to the characters they make. Here is an amount in cents shown as dollars:

```forth
: .MONEY ( cents -- ) S>D <# # # '.' HOLD #S '$' HOLD #> TYPE ;
12345 .MONEY      \ → $123.45
5 .MONEY          \ → $0.05
```

Read it from the right: a `$`, the whole dollars, a point, and two digits of cents. The two `#`s always produce two digits, so 5 cents keeps its zeros. That also makes two-digit times easy:

```forth
: .## ( n -- ) 0 <# # # #> TYPE ;
: .HHMM ( hours minutes -- ) SWAP .## ':' EMIT .## ;
9 5 .HHMM         \ → 09:05
```

`SIGN` adds a minus sign. It needs the original number, so keep a copy for it underneath:

```forth
: N>S ( n -- c-addr u ) DUP ABS 0 <# #S ROT SIGN #> ;
-42 N>S TYPE      \ → -42
```

`N>S` leaves the text instead of printing it, ready to be stored with `PLACE` or drawn on the screen with the graphics words in Chapter 15.

### Exercises

1. Print the alphabet with a loop and `EMIT`.
2. Write `COUNT-CHAR ( c-addr u char -- n )` that counts how often a character appears in a string. How many `a`s are there in `banana`?
3. Write `PALINDROME? ( c-addr u -- flag )` that checks whether a string reads the same backwards. Try `racecar` and `rocket`.
4. Write `.TIMER ( seconds -- )` that prints 3725 as `01:02:05`.
5. Write `.CAPS ( c-addr u -- )` that prints a string in capitals without changing it in memory.

## 9. Words that make words

So far, words have been things to run. This chapter treats them as things to pass around and build. It covers execution tokens, which let a program choose a word at run time; `CREATE` and `DOES>`, which make new *kinds* of word; structures; and immediate words, which extend the compiler itself. Together they are what make Forth a language you can reshape to fit the problem.

### Execution tokens

`'` (tick) finds the next word and leaves its *execution token*, a number that stands for the word. `EXECUTE` runs a word from its token:

```forth
: GREET ( -- ) ." Hello" ;
' GREET EXECUTE   \ → Hello
```

Inside a definition, use `[']` to compile the token of the word that follows. An execution token is an ordinary number, so it can be stored in a variable or a table. Here is a table of actions, chosen by number:

```forth
: HELLO ( -- ) ." Hello" ;
: GOODBYE ( -- ) ." Goodbye" ;
CREATE ACTIONS ' HELLO , ' GOODBYE ,
: DO-ACTION ( n -- ) CELLS ACTIONS + @ EXECUTE ;
1 DO-ACTION       \ → Goodbye
```

A menu, a command interpreter or the states of a game can all work like this.

### Words that take words

A word can take an execution token as an argument and run it as often as it likes. `EACH` runs a word on every cell of an array:

```forth
: EACH ( addr n xt -- ) -ROT CELLS BOUNDS ?DO I @ OVER EXECUTE CELL +LOOP DROP ;
CREATE NUMS 3 , 1 , 4 , 1 , 5 ,
NUMS 5 ' . EACH   \ → 3 1 4 1 5
```

`CELL` is CalcForth's name for `1 CELLS`. CalcForth has a few words of this kind built in: `TIMES` ( xt n -- ) runs a word n times, and `TIME-IT` ( xt -- ) runs it and prints how long it took, which Chapter 18 uses to measure speed.

`:NONAME` makes a word without a name and leaves its execution token. It is handy for a word that is only ever passed to another one:

```forth
:NONAME ( n -- ) DUP * . ;  NUMS 5 ROT EACH   \ → 9 1 16 1 25
```

### Deferred words

`DEFER` makes a word whose action is decided later, and `IS` sets it. Unlike redefining a word (Chapter 4), changing a deferred word affects the words compiled before the change too, so it is the way to let a program be changed or extended without loading it again:

```forth
DEFER GREETING
: WELCOME ( -- ) GREETING ."  to the PicoCalc" ;
' HELLO IS GREETING
WELCOME           \ → Hello to the PicoCalc
' GOODBYE IS GREETING
WELCOME           \ → Goodbye to the PicoCalc
```

A deferred word that has not been set stops with the error `deferred word not set`.

### CREATE and DOES>

Chapter 7 used `CREATE` to name an area of memory. `DOES>` adds an action to a word made with `CREATE`, and the pair lets you write *defining words*, words that make new words of a kind you design. Here is a defining word for counters that add one each time they are used:

```forth
: COUNTER ( "name" -- ) CREATE 0 , DOES> ( -- n ) 1 OVER +! @ ;
COUNTER HITS
HITS . HITS . HITS .   \ → 1 2 3
```

A defining word has two halves. The part before `DOES>` runs when the defining word is used, here when `COUNTER HITS` makes `HITS`: `CREATE` makes the new word and `0 ,` gives it one cell of data. The part after `DOES>` runs each time the new word is used, with the address of its data on the stack: it adds one to the cell and fetches the new count.

The arrays of Chapter 7 are easier with a defining word, because each array can work out its own addresses:

```forth
: ARRAY ( n "name" -- ) CREATE CELLS ALLOT DOES> ( i -- addr ) SWAP CELLS + ;
10 ARRAY DEPTHS
21 3 DEPTHS !
3 DEPTHS @ .      \ → 21
```

Defining words also remove repetition. Chapter 4 defined `MINUTES`, `HOURS` and `DAYS` one by one; a defining word for units makes each of them a single line:

```forth
: UNIT ( n "name" -- ) CREATE , DOES> ( n -- n' ) @ * ;
60 UNIT MINUTES
3600 UNIT HOURS
86400 UNIT DAYS
2 DAYS 3 HOURS + .   \ → 183600
```

### Structures

A *structure* describes a record with named fields, such as a point with an x and a y, or a player with a score and a position. `BEGIN-STRUCTURE` and `END-STRUCTURE` give the record a name and a size, and each field word adds its offset to an address:

```forth
BEGIN-STRUCTURE POINT
   FIELD: P.X
   FIELD: P.Y
END-STRUCTURE
POINT .           \ → 8
CREATE HOME POINT ALLOT
10 HOME P.X !  20 HOME P.Y !
HOME P.Y @ .      \ → 20
```

`POINT` is the size of one record in bytes. `FIELD:` makes a cell-sized field and `CFIELD:` a byte-sized one; CalcForth adds `WFIELD:` for 16 bits, and `+FIELD` ( n "name" -- ) makes a field of any size. Field names often start with the structure's initial, as here, because all field names share the dictionary.

### Immediate words

Chapter 4 said that *immediate* words run even while a definition is being compiled. `IMMEDIATE` makes the most recent word immediate, and `POSTPONE` compiles a word into the definition that is being built instead of running it. With them you can add to the compiler. This adds `UNLESS`, an `IF` that runs its words when the flag is false:

```forth
: UNLESS ( flag -- ) POSTPONE 0= POSTPONE IF ; IMMEDIATE
: CHECK ( n -- ) 0> UNLESS ." not positive" THEN ;
-3 CHECK          \ → not positive
```

When `CHECK` is compiled, `UNLESS` runs and compiles `0=` followed by the start of an `IF`, and `THEN` finishes it as usual. `SEE` shows the result, including the jump that `IF` compiles:

```forth
SEE CHECK         \ → : CHECK 0> 0= (0branch) [9] ." not positive" ;
```

### Working things out while compiling

`[` switches to interpreting in the middle of a definition and `]` switches back. `LITERAL` compiles a number from the stack, so a calculation can be done once, while the word is compiled, instead of every time it runs:

```forth
: SECS/DAY ( -- n ) [ 60 60 * 24 * ] LITERAL ;
SEE SECS/DAY      \ → : SECS/DAY 86400 ;
```

### EVALUATE

`EVALUATE` ( c-addr u -- ) interprets a string as if it had been typed. A program can build Forth code as text and then run it:

```forth
S" 2 3 + ." EVALUATE   \ → 5
```

### Exercises

1. Write `CALC ( a b n -- result )` that applies `+`, `-`, `*` or `/` to a and b for n = 0 to 3, using a table of execution tokens.
2. Write a defining word `BYTES ( n "name" -- )` that makes an array of n bytes, where `i name` gives the address of byte i.
3. Write `ANY? ( addr n xt -- flag )` that is true if the word xt, given a cell of the array, returns true for any of them. Use it to ask whether `NUMS` holds an even number.
4. Make a deferred word `SHOUT` and set it so that it prints `HEY`, then change it to print `hey`.
5. Some Forths spell `THEN` as `ENDIF`. Define `ENDIF` so that it works in CalcForth too.

## 10. Floating point

Chapter 3 showed how far whole numbers can go. For science, engineering and anything with square roots or angles, CalcForth also has *floating-point* numbers: IEEE double precision, with about 15 significant digits and a range up to about 10³⁰⁸.

### Typing a float

A floating-point number needs an exponent, an `E` followed by a power of ten, even when the power is zero. `F.` prints one:

```forth
1.5E0 2.25E0 F+ F.    \ → 3.75
2E0 FSQRT F.          \ → 1.4142135623731
```

Without the exponent, a number with a point in it is not a float. A point at the end makes a double integer (Chapter 3), and a point in the middle is not a number at all:

```forth
1.5                   \ → 1.5 ? undefined word
```

The exponent can be negative, and a lower-case `e` works too: `-2e-3` is −0.002.

### The float stack

Floats live on a stack of their own, separate from the data stack, with room for 64 of them. Stack comments show it with `F:`, so `F+` is `( F: r1 r2 -- r3 )`. The status line shows the top float after the data stack, and `F.S` lists them all.

The float stack has its own versions of the stack words: `FDUP`, `FDROP`, `FSWAP`, `FOVER`, `FROT`, `FNIP`, `FTUCK` and `FDEPTH`. Integers move across with `S>F`, and back with `F>S`, which drops the fraction, or CalcForth's `FROUND>S`, which rounds:

```forth
10 S>F 3E0 F/ F.      \ → 3.33333333333333
3.7E0 F>S .           \ → 3
3.7E0 FROUND>S .      \ → 4
```

### Arithmetic and functions

| Word | Stack | Meaning |
|---|---|---|
| `F+` `F-` `F*` `F/` | ( F: r1 r2 -- r3 ) | arithmetic |
| `FNEGATE` `FABS` | ( F: r -- r' ) | change or drop the sign |
| `FMAX` `FMIN` | ( F: r1 r2 -- r3 ) | larger, smaller |
| `FSQRT` `FSQUARE` | ( F: r -- r' ) | square root, square |
| `F**` | ( F: r1 r2 -- r3 ) | r1 to the power r2 |
| `FEXP` `FLN` `FLOG` | ( F: r -- r' ) | e to the power, natural and base-10 logarithms |
| `FSIN` `FCOS` `FTAN` | ( F: r -- r' ) | trigonometry, in radians |
| `FASIN` `FACOS` `FATAN` | ( F: r -- r' ) | inverses |
| `FATAN2` | ( F: y x -- r ) | the angle of the point (x, y) |
| `FLOOR` `FROUND` `FTRUNC` | ( F: r -- r' ) | round down, to nearest, towards zero |
| `PI` | ( F: -- r ) | π |
| `DEG>RAD` `RAD>DEG` | ( F: r -- r' ) | convert angles |
| `FHYPOT` | ( F: x y -- r ) | the length √(x² + y²) |

`PI`, `DEG>RAD`, `RAD>DEG`, `FSQUARE` and `FHYPOT` are CalcForth extras.

```forth
2E0 10E0 F** F.       \ → 1024.
30E0 DEG>RAD FSIN F.  \ → 0.5
3E0 4E0 FHYPOT F.     \ → 5.
```

Whole numbers are printed with a point at the end, as a reminder that they are floats.

### Printing floats

`F.` shows up to `PRECISION` significant digits, which starts at 15, and leaves off zeros at the end. `SET-PRECISION` changes it:

```forth
PI F.                 \ → 3.14159265358979
5 SET-PRECISION PI F. \ → 3.1416
15 SET-PRECISION
```

`F.` always writes the number out in full, which is unwieldy for very large or very small ones. `FS.` uses scientific notation instead, and `FE.` engineering notation, where the exponent is a multiple of 3:

```forth
6.02E23 FS.           \ → 6.02000000000000E23
12345.678E0 FE.       \ → 12.3456780000000E3
```

For tables, CalcForth's `F.R` ( F: r ) ( width places -- ) prints a fixed number of decimal places, right-aligned:

```forth
.( [) PI 8 3 F.R .( ])   \ → [   3.142]
```

### Comparing floats

`F<`, `F>`, `F=`, `F0<` and `F0=` take floats and leave their flags on the data stack, ready for `IF`. Be careful with `F=`, though. Most decimal fractions cannot be stored exactly in binary, so a calculation can be very slightly off:

```forth
0.1E0 0.2E0 F+ 0.3E0 F= .   \ → 0
0.1E0 0.2E0 F+ F.           \ → 0.3
17 SET-PRECISION 0.1E0 0.2E0 F+ F.   \ → 0.30000000000000004
15 SET-PRECISION
```

`F.` rounds the tiny error away, but `F=` sees it. To compare two results, check that they are close enough:

```forth
0.1E0 0.2E0 F+ 0.3E0 F- FABS 1E-9 F< .   \ → -1
```

CalcForth follows the IEEE rules when a result is out of range, so a calculation gives infinity (`inf`) or "not a number" (`nan`) instead of stopping with an error. Dividing by zero gives `inf`.

### Variables, constants and values

`FVARIABLE`, `FCONSTANT` and `FVALUE` work like their integer cousins, with `F@` and `F!` to fetch and store:

```forth
FVARIABLE RATE
0.05E0 RATE F!
RATE F@ F.            \ → 0.05
9.81E0 FCONSTANT G
```

### Two examples

A stone dropped from a height h takes √(2h ÷ g) seconds to fall. From 20 metres:

```forth
: FALL-TIME ( F: metres -- seconds ) 2E0 F* G F/ FSQRT ;
20E0 FALL-TIME F.     \ → 2.01927510938461
```

Money grows by (1 + rate)ⁿ over n years. This word takes the years from the data stack and the amount and rate from the float stack, so it has two stack comments:

```forth
: COMPOUND ( years -- ) ( F: amount rate -- amount' ) 1E0 F+ S>F F** F* ;
1000E0 0.05E0 10 COMPOUND 10 2 F.R   \ → 1628.89
```

Floating point is slower than integer arithmetic. That does not matter for a calculation like these, but in a loop that runs millions of times, such as a fractal drawing, the scaled integers of Chapter 3 can make a program noticeably faster.

### Exercises

1. What is the area of a circle with a radius of 2.5?
2. Convert 100 km/h into metres per second.
3. Write `QUADRATIC ( F: a b c -- x1 x2 )` that solves ax² + bx + c = 0 with the formula (−b ± √(b² − 4ac)) ÷ 2a. Try it on x² − 5x + 6 = 0.
4. Write `FDIST ( F: x1 y1 x2 y2 -- d )` that gives the distance between two points. How far is (1, 2) from (4, 6)?
5. Print a table of the sines of 0, 15, 30, ... 90 degrees, with four decimal places.

## 11. Local variables and errors

This chapter covers two things that make bigger programs easier to write: local variables, for words that would otherwise juggle too many numbers, and Forth's way of dealing with errors.

### Local variables

Some words need four or five numbers at once, and keeping them in order on the stack becomes a puzzle. *Local variables*, or *locals*, give them names instead. They go in braces at the start of a definition:

```forth
: BOX-VOLUME {: length width height -- v :} length width * height * ;
2 3 4 BOX-VOLUME .   \ → 24
```

When `BOX-VOLUME` starts, the locals take their values from the stack, the last name getting the top number. Inside the word, a local's name pushes its value. The part after `--` is only a comment, like a stack comment, and ends at `:}`. When the word finishes, its locals disappear.

Here is `SCALE2` from Chapter 4 again, without the return-stack juggling:

```forth
: SCALE2 {: x y n -- x' y' :} x n * y n * ;
3 4 10 SCALE2 .S  \ → <2> 30 40
ABORT
```

Names after a `|` are extra locals that do not take a value from the stack. `TO` changes a local, and CalcForth's `+TO` adds to one:

```forth
: SUM-TO {: n | total -- sum :} 0 TO total  n 1+ 1 ?DO I +TO total LOOP  total ;
100 SUM-TO .      \ → 5050
```

CalcForth starts these extra locals at zero, but the standard does not promise that, so it is good practice to set them first, as here.

Locals hold single numbers: there are no float or double locals. Keep floats on the float stack, or in `FVARIABLE`s.

Should you use locals everywhere? Most Forth programmers think not. Short words with two or three stack items are clearer without them, and juggling is often a sign that a word should be split up. But for a word that really does need many values at once, such as drawing a shape from x, y, width, height and colour, locals make the code far easier to read.

### Errors are THROWs

When something goes wrong, CalcForth stops what it is doing, prints a message and goes back to the prompt with the stack emptied:

```forth
10 0 / .          \ → division by zero
```

Every error has a number. Behind the scenes, the word that found the problem *throws* its error number with `THROW`, and the prompt catches it and prints the message. The standard numbers the common errors:

| Code | Meaning |
|---|---|
| −1 | `ABORT` |
| −2 | `ABORT"` (with its own message) |
| −4 | stack underflow |
| −9 | invalid memory address |
| −10 | division by zero |
| −13 | undefined word |
| −14 | interpreting a compile-only word |
| −28 | user interrupt (Brk) |

CalcForth adds −300 for a missing SD card, −310 to −324 for network errors, which Chapters 19 to 21 describe, and −350 to −363 for pins, buses and Bluetooth, which Chapters 18 and 20 describe. Appendix A lists them all.

### ABORT"

`ABORT"` ( flag -- ) is the easiest way to stop with your own message. It checks a flag, and if the flag is true it prints the message and stops:

```forth
: CHECK-AGE ( n -- ) 0< ABORT" negative age" ;
-5 CHECK-AGE      \ → negative age
```

### THROW

`THROW` ( n -- ) does nothing if n is zero; any other number stops with that error. Your own errors should use positive numbers, because the standard keeps the negative ones for the system. The prompt prints an error number it does not know like this:

```forth
42 THROW          \ → error 42
```

### CATCH

`CATCH` ( xt -- n ) runs a word, like `EXECUTE`, but catches any error it throws. It leaves 0 on top of the word's results if all went well, or the error number if not:

```forth
: SAFE-DIV ( a b -- q ) DUP 0= IF -10 THROW THEN / ;
10 2 ' SAFE-DIV CATCH .S   \ → <2> 5 0
ABORT
10 0 ' SAFE-DIV CATCH .S   \ → <3> 10 0 -10
ABORT
```

After an error, `CATCH` puts the stack back to the depth it had before the word started, so the two arguments are still there, with the error number on top. A program usually tests the number and decides what to do:

```forth
: DIVIDE ( a b -- )
   ['] SAFE-DIV CATCH IF 2DROP ." can't divide by zero" ELSE . THEN ;
10 2 DIVIDE       \ → 5
10 0 DIVIDE       \ → can't divide by zero
```

`ERROR$` ( n -- c-addr u ) gives the message for an error number, so a program that has caught an error can still say what went wrong:

```forth
-10 ERROR$ TYPE   \ → division by zero
```

Brk is an error too, number −28, so `CATCH` can catch it. A program can use that to tidy up when it is interrupted, then pass the error on.

### Tidying up after an error

Some words change something that must be put back afterwards. This one prints a number in octal by changing `BASE`, and uses `CATCH` so that `BASE` is restored even if printing fails. `THROW` then passes the error on, or does nothing if there was none:

```forth
: .OCTAL ( n -- ) BASE @ >R OCTAL ['] . CATCH R> BASE ! THROW ;
64 .OCTAL         \ → 100
.OCTAL            \ → stack underflow
BASE @ .          \ → 10
```

Without the `CATCH`, the error in the second line would have left the PicoCalc counting in octal. The same pattern turns the cursor back on, closes a file or stops a sound, whatever goes wrong.

When an error happens while a file is being loaded, CalcForth also shows the file name, the line number and the line itself, with a marker under the word that failed. Chapter 13 covers files.

### Exercises

1. Rewrite `SWAP-VARS` from Chapter 7 with locals.
2. Write `RANGE-CHECK ( n lo hi -- n )` with locals, using `ABORT"` to stop with the message `out of range` if n is outside lo to hi.
3. Write `PERCENT ( part whole -- n )` that throws error 1 when the whole is zero. Then write `.PERCENT ( part whole -- )` that prints the percentage followed by `%`, or `no total` when there is an error.
4. What does `0 THROW` do? Why is that useful after `CATCH`?
5. Write `WITH-BASE ( xt base -- )` that runs a word with `BASE` set to another base, and always puts `BASE` back. Use it to print 255 in binary.

## 12. Bigger programs

You now know most of the Forth language. This chapter adds the tools for organising a program that runs to hundreds of lines: word lists to keep names apart, memory that can be borrowed and given back, and code that compiles only when it should. It ends with advice on style and a complete program, Conway's Game of Life.

### Word lists

Every word lives in a *word list*, and the *search order* says which word lists the interpreter looks in, and in what order. `ORDER` shows it. At start-up there is only one, `FORTH`, which holds every built-in word:

```forth
ORDER             \ → FORTH   ( compiling into FORTH )
```

A program with many helper words can keep them in a word list of their own, so that their names do not clash with yours. `VOCABULARY` makes a named word list. `ALSO GAME` adds it to the front of the search order, `DEFINITIONS` makes new words go into it, and `PREVIOUS` takes it out of the search order again:

```forth
VOCABULARY GAME
ALSO GAME DEFINITIONS
: SECRET ( -- ) ." found me" ;
PREVIOUS DEFINITIONS
SECRET            \ → SECRET ? not in the search order
ALSO GAME SECRET PREVIOUS   \ → found me
```

`ONLY FORTH` puts the search order back to how it was at start-up.

CalcForth says *not in the search order*, rather than *undefined word*, when a word exists but none of the word lists being searched holds it.

Use a vocabulary's name after `ALSO`. On its own, the name *replaces* the first word list in the search order instead of adding to it. At start-up that first word list is `FORTH` itself, so typing `GAME` alone leaves only the words in `GAME`, and even `DUP` is then `not in the search order`. Typing `FORTH` puts things right. It is found whatever the search order holds, and so are `ONLY`, `ALSO`, `PREVIOUS`, `DEFINITIONS`, `ORDER` and `WORDS`.

The standard also has nameless word lists, made by `WORDLIST`, and `GET-ORDER` and `SET-ORDER` to change the search order directly. CalcForth's own compiler words live in a word list called `INTERNALS`; `ALSO INTERNALS WORDS PREVIOUS` lists them, if you are curious.

### Memory from the heap

The dictionary only grows, apart from what `MARKER` removes. For memory that a program needs for a while and then gives back, CalcForth has a *heap*:

| Word | Stack | Meaning |
|---|---|---|
| `ALLOCATE` | ( u -- addr ior ) | borrow u bytes |
| `FREE` | ( addr -- ior ) | give them back |
| `RESIZE` | ( addr u -- addr' ior ) | change the size of a block |
| `HEAP-UNUSED` | ( -- u ) | free heap bytes |

`ior` is an I/O result: 0 for success, or an error number, ready for `THROW`. That makes `ALLOCATE THROW` the usual way to ask for memory, since it stops the program if there is none to be had. The heap is 128 KB with a Pico 2, 64 KB with a Pico 2 W and 48 KB with the original Pico.

A *linked list* is a typical use. Each item is a small block of heap memory that holds a value and the address of the next item, so the list can grow and shrink one item at a time:

```forth
BEGIN-STRUCTURE NODE
   FIELD: N.NEXT
   FIELD: N.VALUE
END-STRUCTURE
0 VALUE ITEMS
: ADD-ITEM ( n -- )
   NODE ALLOCATE THROW  TUCK N.VALUE !  ITEMS OVER N.NEXT !  TO ITEMS ;
: .ITEMS ( -- ) ITEMS BEGIN ?DUP WHILE DUP N.VALUE @ . N.NEXT @ REPEAT ;
: FREE-ITEMS ( -- )
   ITEMS BEGIN ?DUP WHILE DUP N.NEXT @ SWAP FREE THROW REPEAT  0 TO ITEMS ;
1 ADD-ITEM 2 ADD-ITEM 3 ADD-ITEM
.ITEMS            \ → 3 2 1
FREE-ITEMS .ITEMS \ prints nothing
```

New items go on the front, so the list comes out newest first. `FREE-ITEMS` reads each item's link before giving the item back, because after `FREE` the memory is no longer yours.

### Compiling only what is needed

`[IF]`, `[ELSE]` and `[THEN]` work like `IF`, `ELSE` and `THEN`, but they decide while the program is being read, and they work at the prompt as well as in definitions. `[DEFINED]` and `[UNDEFINED]` check whether a word exists. Together they let one file suit different Forth systems, or different PicoCalcs. This defines `CELL` only if it is missing:

```forth
[UNDEFINED] CELL [IF] 1 CELLS CONSTANT CELL [THEN]
```

And this line prints a different message on the Pico 2 W firmware, which has the networking words, than on the others:

```forth
[DEFINED] WIFI? [IF] .( Wi-Fi is available) [ELSE] .( No Wi-Fi here) [THEN]
```

### Writing a bigger program

Forth gives you a lot of freedom, so a few habits matter more than in most languages:

- **Build from the bottom up.** Write the simplest words first and test each one at the prompt before writing the words that use it. A word that works is a word you never have to think about again.
- **Give every word a stack comment**, and check that the word really does what it says. Most Forth bugs are stack bugs.
- **Keep words short.** If a word needs a comment to explain its middle, the middle probably wants to be a word of its own.
- **Choose names that make the top-level words read like a description.** `GLIDER 4 GENERATIONS SHOW` needs no comment.
- **Watch the status line.** If the stack is not empty after a word that should leave nothing, something is wrong.
- **Keep programs in files** (Chapter 13), with a `MARKER` at the top, so you can edit, remove and reload them in seconds.

### Example: the Game of Life

John Conway's Game of Life is played on a grid of cells, each alive or dead. At each step, a live cell with two or three live neighbours survives, a dead cell with exactly three comes to life, and every other cell dies or stays dead. Simple rules, surprising patterns.

This version keeps the grid in two byte arrays, one for the current generation and one for the next, and prints it as text. The grid wraps round at the edges, so a pattern that walks off one side comes back on the other.

```forth
16 CONSTANT GRID-W
6 CONSTANT GRID-H
GRID-W GRID-H * CONSTANT GRID-SIZE
CREATE OLD GRID-SIZE ALLOT
CREATE NEW GRID-SIZE ALLOT
: CELL# ( x y -- offset )
   GRID-H + GRID-H MOD GRID-W *  SWAP GRID-W + GRID-W MOD + ;
: ALIVE? ( x y -- 0|1 ) CELL# OLD + C@ ;
: NEIGHBOURS {: x y -- n :}
   0  2 -1 DO 2 -1 DO  x I + y J + ALIVE? +  LOOP LOOP
   x y ALIVE? - ;
: RULE ( alive n -- 0|1 ) SWAP IF 2 4 WITHIN ELSE 3 = THEN 1 AND ;
: STEP ( -- )
   GRID-H 0 DO GRID-W 0 DO
      I J ALIVE?  I J NEIGHBOURS  RULE  I J CELL# NEW + C!
   LOOP LOOP
   NEW OLD GRID-SIZE MOVE ;
: GENERATIONS ( n -- ) 0 ?DO STEP LOOP ;
: SHOW ( -- )
   GRID-H 0 DO CR GRID-W 0 DO I J ALIVE? IF '#' ELSE '.' THEN EMIT LOOP LOOP ;
: LIFE! ( x y -- ) CELL# OLD + 1 SWAP C! ;
: GLIDER ( -- )
   OLD GRID-SIZE ERASE  1 0 LIFE!  2 1 LIFE!  0 2 LIFE!  1 2 LIFE!  2 2 LIFE! ;
```

A few notes on how it works:

- `CELL#` adds the grid size before taking the remainder, so that −1 wraps round to the last column or row.
- `NEIGHBOURS` adds up the 3 × 3 block around a cell, then subtracts the cell itself. With x and y needed inside two loops, this is a word where locals earn their keep.
- `RULE` turns the flags from `WITHIN` and `=` into 1 or 0 with `1 AND`.
- `STEP` writes the new generation into `NEW` and then copies it over `OLD`, so every cell is judged on the same old generation.

A *glider* is a pattern of five cells that walks diagonally across the grid. Here it is at the start, and four generations later, one cell further down and to the right:

```forth
GLIDER SHOW CR
4 GENERATIONS SHOW
```

```
.#..............
..#.............
###.............
................
................
................

................
..#.............
...#............
.###............
................
................
```

Chapter 16 turns it into a colour display on a bigger grid that runs until a key is pressed.

### Exercises

1. Add `ITEM-COUNT ( -- n )`, which counts the items in the list.
2. Write `SUM-ITEMS ( -- n )`, which adds up their values.
3. Write a `BLINKER ( -- )` that sets up three live cells in a row, and check that it flips between a horizontal and a vertical line on each step.
4. Make a vocabulary `TOOLS`, define a word in it, and use it from the prompt without leaving `TOOLS` in the search order.
5. Write a line with `[DEFINED]` and `[IF]` that defines `SQUARE` as `DUP *` only if CalcForth does not already have one.

## 13. Files and the editor

Everything typed at the prompt is lost when the PicoCalc is switched off. Programs worth keeping live in files on the SD card, where CalcForth can edit them, load them, and run one automatically at start-up.

### The SD card

CalcForth reads cards formatted as FAT32 or exFAT, with long file names and directories. You can take the card out and put it back while CalcForth is running; it notices and carries on. If the card has a directory called `/forth`, CalcForth makes it the current directory at start-up, which keeps your programs apart from everything else on the card.

The *shell words* work like the commands of a computer's command line. Each takes its file or directory name from the rest of the line:

| Word | Meaning |
|---|---|
| `LS` or `DIR` [path] | list a directory |
| `CD` path | change the current directory |
| `PWD` | print the current directory |
| `MKDIR` path, `RMDIR` path | make, remove a directory |
| `RM` file | delete a file |
| `MV` old new | rename or move a file |
| `CP` from to | copy a file |
| `CAT` file | print a file |
| `DF` | free and total space on the card |

Paths use `/`, as on Linux or a Mac. A path that starts with `/` begins at the top of the card; any other path starts from the current directory, and `..` means the directory above.

`LS` shows each file's size in bytes and marks directories with `<DIR>`:

```forth
\ Needs a PicoCalc with these files on its card
LS
```

```
  214   hello.fs
  937   autoexec.fs
  <DIR> games/
2 file(s), 1 dir(s)
```

Without a card, file words stop with error −300, `no SD card`.

### The editor

`EDIT name` opens a file in CalcForth's full-screen editor, creating it if it does not exist. `EDIT` on its own opens the last file again. Forth source is shown in colour: definitions, comments, strings, numbers and control-flow words each have their own.

```forth
\ Waits for you to finish editing
EDIT hello.fs
```

![The editor with hello.fs open, in the standard font](images/editor.png)

*The editor with hello.fs open, in the standard font*

The keys are the ones you would expect, plus a few for Forth programming:

| Key | Action |
|---|---|
| Arrows, Home, End, PgUp, PgDn | move around |
| Ctrl+Home, Ctrl+End | top, bottom of the file |
| F2 or Ctrl-S | save |
| F5 or Ctrl-R | save, leave and load the file |
| Esc, F10, Ctrl-Q or Ctrl-X | leave (asking before throwing away changes) |
| Ctrl-F, then F3 | find, find again |
| Ctrl-G | go to a line number |
| Ctrl-K | cut the line (press again to cut more lines) |
| Ctrl-C | copy the line |
| Ctrl-U or Ctrl-V | paste the lines cut or copied |
| Ins | switch between inserting and overwriting |
| Tab | indent to the next multiple of 4 columns |
| F1 | show the keys |

F5 is the one to learn. It saves your work, leaves the editor and loads the file, so the cycle of changing a word and trying it again takes a couple of seconds.

### Loading a file

`INCLUDE name` reads a file and interprets every line in it, exactly as if you had typed them. If the name has no extension and no such file exists, CalcForth tries it with `.fs` added, so `INCLUDE hello` finds `hello.fs`. `REQUIRE name` does the same, but only if the file has not been loaded already, which suits libraries that several programs use. `INCLUDED` ( c-addr u -- ) takes the name from the stack, for programs that load other files.

When a file has an error, CalcForth shows its name, the line number, and the line itself with the faulty word marked. Loading stops there:

```forth
\ Needs bad.fs on the card
INCLUDE bad.fs
```

```
bad.fs:3: PLUSS ? undefined word
  : BROKEN ( -- ) 1 2 PLUSS ;
                      ^^^^^
```

### A program file

A good program file starts with a comment saying what it is, and a `MARKER`. This first line removes the old version of the program, if there is one, before loading the new one, so a program can be edited and loaded again and again without filling the dictionary with old copies:

```forth
\ hello.fs - a first program file
[DEFINED] -HELLO [IF] -HELLO [THEN] MARKER -HELLO

: GREET ( -- ) ." Hello from a file!" ;
```

After `INCLUDE hello.fs`, `GREET` is ready to use, and `-HELLO` removes the program again.

### Start-up: autoexec.fs

At power-up, CalcForth loads `autoexec.fs` from `/forth`, or from the top of the card if there is no `/forth`. Put anything there that you want done every time: choosing a font, setting the time zone, loading your favourite tools. The CalcForth download includes a longer example, with most of its lines commented out. Here is a short one:

```forth
\ Needs a PicoCalc
\ autoexec.fs - run at power-up
1 FONT                  \ the standard 6x12 font
S" America/New_York" TZ \ my time zone (Chapter 18)
INCLUDE /forth/tools.fs \ my own words
.( Ready.) CR
```

If something in `autoexec.fs` goes wrong, hold any key while the PicoCalc starts and CalcForth skips it.

### Reading and writing files

Programs use the standard file words. A file is opened with a *file access method*, `R/O` (read only), `W/O` (write only) or `R/W`, and opening it leaves a *file id* that the other words use. Every one of them leaves an ior, so `THROW` stops the program if anything goes wrong.

| Word | Stack | Meaning |
|---|---|---|
| `CREATE-FILE` | ( c-addr u fam -- fileid ior ) | make a new file, or empty an old one |
| `OPEN-FILE` | ( c-addr u fam -- fileid ior ) | open an existing file |
| `CLOSE-FILE` | ( fileid -- ior ) | close it |
| `WRITE-LINE` | ( c-addr u fileid -- ior ) | write a line |
| `READ-LINE` | ( c-addr u1 fileid -- u2 flag ior ) | read a line of at most u1 characters |
| `WRITE-FILE` `READ-FILE` | ( c-addr u fileid -- ior ) ( c-addr u1 fileid -- u2 ior ) | write, read bytes |
| `FILE-SIZE` | ( fileid -- ud ior ) | size in bytes, as a double number |
| `REPOSITION-FILE` | ( ud fileid -- ior ) | move to a position |
| `DELETE-FILE` `RENAME-FILE` | | as `RM` and `MV`, from a program |
| `FILE-EXISTS?` | ( c-addr u -- flag ) | CalcForth's quick check |

This writes two lines to a new file:

```forth
S" scores.txt" W/O CREATE-FILE THROW VALUE SCORES
S" Ada 120" SCORES WRITE-LINE THROW
S" Grace 95" SCORES WRITE-LINE THROW
SCORES CLOSE-FILE THROW
```

`READ-LINE` reads one line into a buffer and leaves its length, a flag that is false at the end of the file, and an ior. A `BEGIN ... WHILE ... REPEAT` loop reads a whole file. The buffer needs two bytes more than the longest line it accepts:

```forth
CREATE LINE-BUF 82 ALLOT
: SHOW-FILE ( c-addr u -- )
   R/O OPEN-FILE THROW >R
   BEGIN LINE-BUF 80 R@ READ-LINE THROW WHILE CR LINE-BUF SWAP TYPE REPEAT DROP
   R> CLOSE-FILE THROW ;
S" scores.txt" SHOW-FILE
```

```
Ada 120
Grace 95
```

The file id waits on the return stack while the loop runs. That is safe in a `BEGIN` loop, as long as it comes off again before the word ends, but not in a `DO` loop, which keeps its own numbers on the return stack; there, keep the file id in a local. Opening a file that is not there stops with `non-existent file`:

```forth
S" nothere.txt" SHOW-FILE   \ → non-existent file
```

### Reading a directory

`LS` lists a directory for you to read. A program that needs the names itself, to offer a list of files to choose from or to find every `.fs` file, reads the directory one entry at a time with four words that came in CalcForth 1.2.4, much as `READ-LINE` reads a file one line at a time:

| Word | Stack | Meaning |
|---|---|---|
| `DIR-OPEN` | ( c-addr u -- dirid ior ) | open a directory; an empty name means the current one |
| `DIR-READ` | ( c-addr u1 dirid -- u2 flag ior ) | the next name, into a buffer of u1 characters; flag is false when there are no more |
| `DIR-INFO` | ( dirid -- ud time flag ) | the entry just read: its size in bytes, when it last changed, and true if it is a directory |
| `DIR-CLOSE` | ( dirid -- ior ) | close it |

The names come in the order the card keeps them, which is usually the order they were made rather than the alphabet, and `.` and `..` are left out. Up to three directories can be open at once. This word counts the files in a directory and adds up their sizes, passing over the directories inside it. `DIR-READ`'s length is not needed, so `NIP` drops it:

```forth
CREATE NAME-BUF 64 ALLOT
: DU ( c-addr u -- )   \ how many files a directory holds, and their bytes
   DIR-OPEN THROW >R  0 0.
   BEGIN NAME-BUF 64 R@ DIR-READ THROW NIP WHILE
      R@ DIR-INFO IF 2DROP DROP ELSE DROP D+ ROT 1+ -ROT THEN
   REPEAT
   R> DIR-CLOSE THROW
   ROT . ." files, " D. ." bytes" ;
```

The count waits under the total, a double number, and `ROT 1+ -ROT` reaches past the total to add one to it. To try `DU`, make a directory with two small files in it. `WRITE-LINE` ends a line with a line feed, so `Hello` takes six bytes:

```forth
MKDIR demo
: NEW-FILE ( c-addr u -- )   \ a file with one line in it
   W/O CREATE-FILE THROW >R
   S" Hello" R@ WRITE-LINE THROW  R> CLOSE-FILE THROW ;
S" demo/one.txt" NEW-FILE  S" demo/two.txt" NEW-FILE
S" demo" DU                   \ → 2 files, 12 bytes
```

A directory that is not there stops `DIR-OPEN` with `non-existent file`, as `OPEN-FILE` does. The time `DIR-INFO` gives is the one the card's FAT file system keeps, with the date in the top 16 bits and the time of day in the bottom 16; Exercise 6 takes it apart. The Files program among CalcForth's apps (Appendix C) is built on these words.

### Blocks

Before Forth systems had files, they kept programs in *blocks*: numbered pages of 1024 characters, 16 lines of 64. CalcForth keeps them in a file, `blocks.fb` in the current directory (`USE name` picks another), and has the standard block words: `BLOCK`, `BUFFER`, `UPDATE`, `FLUSH`, `LIST`, `LOAD` and `THRU`. They are there for old programs and for those who like them; for new work, ordinary files and the editor are easier.

### Exercises

1. Put the words you wrote for the exercises in Chapter 4 into a file, with a `MARKER` line at the top, and load it.
2. Write `LINE-COUNT ( c-addr u -- n )` that counts the lines in a file.
3. Write `LOG ( c-addr u -- )` that adds a line to the end of a file called `log.txt`, creating the file if it does not exist. (Hint: `FILE-SIZE` and `REPOSITION-FILE` move to the end.)
4. Write `HEAD ( c-addr u n -- )` that prints the first n lines of a file.
5. Add a line to your `autoexec.fs` that shows how much memory is free at start-up.
6. Write `.FAT-DATE ( time -- )` that prints the date in a time from `DIR-INFO` as `2026-12-10`. The date is the top 16 bits: the year since 1980 in the top 7 of them, then the month in 4 and the day in 5.
7. Write `FS-FILES ( c-addr u -- )` that prints the names of the files in a directory that end in `.fs`.

## 14. The console

The second half of this book is about the PicoCalc itself: its screen, keyboard, sound, hardware and, on the Pico 2 W, the network. It starts with the *console*, the text screen you have been typing on all along.

### Fonts and screen size

The PicoCalc's screen is 320 pixels square. CalcForth has three fonts for the console, and the number of columns and rows depends on which is in use:

| `FONT` | Glyphs | Columns × rows |
|---|---|---|
| `0 FONT` | 5 × 8 pixels | 64 × 39 |
| `1 FONT` | 6 × 12 pixels (the default) | 53 × 26 |
| `2 FONT` | 8 × 16 pixels | 40 × 19 |

`FONT` clears the screen. `COLS` and `ROWS` give the size of the console in the current font, and `CHAR-SIZE` ( -- w h ) the size of a character in pixels:

```forth
2 FONT COLS . ROWS .   \ → 40 19
1 FONT
```

The small font fits a lot on the screen, at the price of being hard to read; the large one is good for anything that will be read at arm's length, such as a clock. Hiding the status line (below) gives one more row in fonts 0 and 2.

### Moving the cursor

| Word | Stack | Meaning |
|---|---|---|
| `PAGE` or `CLS` | ( -- ) | clear the screen, cursor to the top left |
| `AT-XY` | ( col row -- ) | move the cursor; the top left is 0 0 |
| `AT-XY?` | ( -- col row ) | where the cursor is |
| `?CR` | ( -- ) | start a new line unless already at the start of one |
| `CURSOR-OFF` `CURSOR-ON` | ( -- ) | hide or show the cursor |

`AT-XY` makes the console a canvas for text: a program can write anywhere on the screen, in any order. Printing on the bottom line, or a `CR` there, scrolls the whole screen up, so full-screen programs avoid the last line or put up with the scroll.

### Colour

`INK` and `PAPER` ( n -- ) choose the text and background colours from a palette of 16:

| | | | |
|---|---|---|---|
| 0 black | 4 blue | 8 grey | 12 bright blue |
| 1 red | 5 magenta | 9 bright red | 13 bright magenta |
| 2 green | 6 cyan | 10 bright green | 14 bright cyan |
| 3 yellow | 7 white (light grey) | 11 bright yellow | 15 bright white |

The console starts with 15 on 0, bright white on black. `PALETTE!` ( color n -- ) changes a palette entry to any colour, given as the 16-bit number that Chapter 15's `RGB` makes, and `PALETTE@` reads one back. This turns grey into orange:

```forth
255 128 0 RGB 8 PALETTE!
8 PALETTE@ H.     \ → FC00
```

### Graphics characters

Character codes 128 to 159 are drawn as lines, blocks and symbols in every font, for frames, bars and simple pictures made of text:

| Code | | Code | | Code | | Code | |
|---|---|---|---|---|---|---|---|
| 128 | ─ | 136 | ┬ | 144 | ░ | 152 | ● |
| 129 | │ | 137 | ┴ | 145 | ▒ | 153 | ♥ |
| 130 | ┌ | 138 | ┼ | 146 | ▓ | 154 | ♦ |
| 131 | ┐ | 139 | █ | 147 | ← | 155 | ♣ |
| 132 | └ | 140 | ▀ | 148 | ↑ | 156 | ♠ |
| 133 | ┘ | 141 | ▄ | 149 | → | 157 | ✓ |
| 134 | ├ | 142 | ▌ | 150 | ↓ | 158 | ▲ |
| 135 | ┤ | 143 | ▐ | 151 | ■ | 159 | ▼ |

`131 EMIT` draws ┐. Over the serial port (Chapter 22), these characters are sent in UTF-8, so a terminal program shows them too.

### Example: frames and bars

These words draw a frame of any size with the line characters, and a bar chart from the block characters:

```forth
: HLINE ( n -- ) 0 ?DO 128 EMIT LOOP ;
: BOX {: col row w h -- :}
   col row AT-XY  130 EMIT  w 2 - HLINE  131 EMIT
   h 1- 1 ?DO  col row I + AT-XY 129 EMIT  col w + 1- row I + AT-XY 129 EMIT  LOOP
   col row h + 1- AT-XY  132 EMIT  w 2 - HLINE  133 EMIT ;
: BAR ( percent width -- ) TUCK 100 */ DUP 0 ?DO 139 EMIT LOOP - 0 ?DO 144 EMIT LOOP ;
: SWATCHES ( -- ) 16 0 DO I INK 139 EMIT 139 EMIT 139 EMIT LOOP 15 INK ;
```

`BOX` takes a position and a size, and has enough numbers to juggle that locals make it much clearer. `BAR` draws a bar `width` characters wide with `percent` of it filled. This screen uses them all:

```forth
PAGE
14 INK 1 1 51 5 BOX
15 INK 4 3 AT-XY ." CalcForth on the PicoCalc"
2 7 AT-XY ." The 16 colours of the palette:"
2 9 AT-XY SWATCHES
2 11 AT-XY ." Box drawing and block graphics:"
2 13 AT-XY 10 INK 75 30 BAR 15 INK ."  75%"
2 15 AT-XY 9 INK 153 EMIT 154 EMIT 155 EMIT 156 EMIT 15 INK SPACE
   147 EMIT 148 EMIT 149 EMIT 150 EMIT SPACE 157 EMIT 158 EMIT 159 EMIT 152 EMIT 151 EMIT
11 INK 2 17 AT-XY ." Yellow text" 15 INK ."  and " 4 PAPER ."  white on blue " 0 PAPER
2 20 AT-XY
```

![The console demonstration: a frame, the palette, a bar and some symbols](images/console.png)

*The console demonstration: a frame, the palette, a bar and some symbols*

### The status line

The top line of the screen shows the number base, the stack depth and the top three items (with `..` in front when there are more), the top of the float stack, the time once the clock is set, and the battery level, with a `+` while it is charging. While a definition is being compiled, `COMPILE` replaces the base. On the Pico 2 W it also shows the state of the Wi-Fi.

`STATUS-OFF` hides it, for programs that want the whole screen, and `STATUS-ON` brings it back; both clear the screen. The status line is redrawn at every prompt, and `STATUS-UPDATE` redraws it at once from a running program.

### ANSI escape sequences

The console understands the escape sequences of the VT100 terminal and its successors. Programs written for a terminal therefore work on the PicoCalc's screen, and a program that uses them looks the same on the PicoCalc and in a terminal program connected to it. Each sequence starts with the Escape character, code 27, and a `[`:

```forth
: ESC[ ( -- ) 27 EMIT '[' EMIT ;
ESC[ ." 1;31m" ." Bright red" ESC[ ." 0m"   \ → Bright red
```

CalcForth handles cursor movement, erasing, inserting and deleting characters and lines, colours (in the 16-colour, 256-colour and 24-bit forms, which it maps to the nearest palette entry), saving and restoring the cursor, and hiding and showing it.

The console can go further and be another computer's terminal. `1 TERMINAL-MODE` makes it a VT100 with the additions of xterm, the terminal of Unix's windows, so that programs such as the editor `vi` or `top` work on it over a network connection; `2 TERMINAL-MODE` makes it a VT52, `3 TERMINAL-MODE` a dumb terminal that only prints, and `0 TERMINAL-MODE` puts back CalcForth's own console. `TERMINAL-KEY` ( key -- c-addr u ) gives the bytes such a terminal sends for a key, the arrows included. Chapter 20 has the connections to use them with, the manual has the details, and the Terminal program in the apps puts them together.

### A few more words

`REDRAW` repaints the whole console, `DISPLAY` ( flag -- ) turns the screen off and on again (the console carries on underneath), and `OUT` is a variable holding the column the next character will be printed in.

### Exercises

1. Print your name in the middle of the screen, working out the position from `COLS` and `ROWS`.
2. Write `.COLOURS ( -- )` that prints the numbers 0 to 15, each in its own colour.
3. Use `BOX` to draw a frame around the whole screen, and put a title in the top edge.
4. Write `PROGRESS ( -- )` that fills a bar from 0% to 100% over about five seconds. `MS` ( u -- ) waits for u milliseconds.
5. Make palette entry 8 orange, as in the chapter, and print a warning in it.

## 15. Graphics

Under the console is a 320 × 320 colour screen, and CalcForth can draw on every pixel of it. This chapter covers colours, the drawing words, text in graphics, animation, pictures stored in memory and on the SD card, and turtle graphics.

### The screen

Pixel positions are counted from (0, 0) at the top left to (319, 319) at the bottom right, so y grows downwards. The status line covers the top 8 rows of pixels while it is on.

Drawing goes straight to the screen, on top of whatever the console has put there, and the console knows nothing about it. If the console scrolls, it scrolls the picture with it. So a graphics program usually starts with `PAGE CURSOR-OFF`, avoids printing while it draws, and ends with `CURSOR-ON PAGE`. `STATUS-OFF` frees the top rows too.

### Colours

A colour is a 16-bit number, with 5 bits of red, 6 of green and 5 of blue, as Chapter 3 showed. `RGB` ( r g b -- color ) makes one from three values between 0 and 255, and `COLOR` ( color -- ) sets the colour that most drawing words use:

```forth
255 0 0 RGB H.    \ → F800
255 128 0 RGB COLOR
```

There are constants for the common colours: `BLACK`, `WHITE`, `RED`, `GREEN`, `BLUE`, `YELLOW`, `CYAN`, `MAGENTA`, `GRAY`, `DARK-GRAY`, `LIGHT-GRAY`, `ORANGE`, `BROWN`, `PINK`, `PURPLE`, `NAVY`, `TEAL`, `OLIVE`, `MAROON` and `DARK-GREEN`.

### Drawing words

| Word | Stack | Meaning |
|---|---|---|
| `PLOT` | ( x y -- ) | one pixel in the drawing colour |
| `PIXEL` | ( x y color -- ) | one pixel in a given colour |
| `PIXEL@` | ( x y -- color ) | read a pixel back from the screen |
| `LINE` | ( x0 y0 x1 y1 -- ) | a line |
| `RECT` `FILL-RECT` | ( x y w h -- ) | a rectangle, outlined or filled |
| `CIRCLE` `FILL-CIRCLE` | ( x y r -- ) | a circle with centre x, y and radius r |
| `ELLIPSE` `FILL-ELLIPSE` | ( x y rx ry -- ) | an ellipse |
| `TRIANGLE` `FILL-TRIANGLE` | ( x0 y0 x1 y1 x2 y2 -- ) | a triangle |
| `FILL-SCREEN` | ( color -- ) | fill the whole screen |
| `COLOR@` | ( -- color ) | the drawing colour |

Anything that falls off the edge of the screen is simply not drawn. Here is a first picture:

```forth
PAGE CURSOR-OFF
NAVY FILL-SCREEN
YELLOW COLOR 160 150 80 FILL-CIRCLE
BLACK COLOR 130 130 10 FILL-CIRCLE  190 130 10 FILL-CIRCLE
BLACK COLOR 160 175 40 20 FILL-ELLIPSE
YELLOW COLOR 120 155 81 20 FILL-RECT
WHITE COLOR 100 270 S" Hello, PicoCalc!" GTEXT
```

The mouth is a black ellipse with its top half painted over in yellow.

![The first picture, drawn by the code above](images/smile.png)

*The first picture, drawn by the code above*

### Text in pictures

`GTEXT` ( x y c-addr u -- ) draws text at any pixel position in the drawing colour, in the console's current font, leaving the background showing through. `GTEXT-BG` ( x y c-addr u color -- ) fills the background behind the letters with a colour, which is the way to write over a number that changes, such as a score. `N>S` from Chapter 8 turns a number into a string for them.

### Patterns from loops

A loop and `LINE` make surprisingly pretty patterns. These lines run from points on one edge to points on the next, and their envelope is a curve, the old trick of string art. The second word plots one wave of a sine curve, joining each point to the last with a line so that the curve has no gaps:

```forth
: CORNERS ( -- )
   300 0 DO
      CYAN COLOR     10 10 I +  10 I + 310  LINE
      MAGENTA COLOR  310 310 I -  310 I - 10  LINE
   10 +LOOP ;
: Y-OF ( x -- y ) S>F 160E0 F/ PI F* FSIN -100E0 F* F>S 160 + ;
: SINE ( -- )
   GRAY COLOR  10 160 310 160 LINE
   YELLOW COLOR  10 DUP Y-OF
   311 11 DO  2DUP I DUP Y-OF LINE  2DROP I DUP Y-OF  LOOP 2DROP ;
PAGE CURSOR-OFF CORNERS SINE
```

`Y-OF` turns a pixel column into an angle, takes its sine, and scales it to the screen. The `-100E0` makes the curve go up for positive values, because y counts downwards.

![String art and a sine wave](images/lines.png)

*String art and a sine wave*

### Animation

Moving pictures are drawn, rubbed out and drawn again in a new place. Rubbing out is drawing over a shape in the background colour. This ball bounces around the screen until a key is pressed:

```forth
VARIABLE BX  VARIABLE BY  VARIABLE DX  VARIABLE DY
: AXIS {: pos speed lo hi -- :}
   pos @ speed @ +  DUP lo < OVER hi > OR IF speed @ NEGATE speed ! THEN  pos ! ;
: BALL ( color -- ) COLOR BX @ BY @ 8 FILL-CIRCLE ;
```

```forth
\ Runs until you press a key
: BOUNCE ( -- )
   PAGE CURSOR-OFF  160 BX !  100 BY !  3 DX !  2 DY !
   BEGIN
      BLACK BALL
      BX DX 8 311 AXIS  BY DY 16 311 AXIS
      YELLOW BALL  20 MS
   KEY? UNTIL
   KEY DROP  CURSOR-ON PAGE ;
BOUNCE
```

`AXIS` moves one coordinate and reverses its speed when it reaches an edge; it is used once for x and once for y. `KEY?` ( -- flag ) tells whether a key is waiting, without waiting for one, so the loop runs until a key is pressed, and `KEY DROP` then throws the key away. `20 MS` sets the pace: about 50 frames a second.

### Pictures from memory

`BLIT` ( addr x y w h -- ) copies a rectangle of pixels from memory to the screen in one go, which is much faster than plotting them one by one. The pixels are 16-bit colours, row after row. `W!` ( u addr -- ) stores a 16-bit value. This builds a 16 × 16 checkered tile and draws ten of them:

```forth
CREATE TILE 16 16 * 2* ALLOT
: TILE! ( color x y -- ) 16 * + 2* TILE + W! ;
: CHECKER ( -- )
   16 0 DO 16 0 DO
      I 4 / J 4 / XOR 1 AND IF RED ELSE WHITE THEN  I J TILE!
   LOOP LOOP ;
CHECKER
: ROW-OF-TILES ( -- ) 10 0 DO TILE I 30 * 10 + 100 16 16 BLIT LOOP ;
PAGE CURSOR-OFF ROW-OF-TILES
```

Small pictures like this, called *sprites*, are the building blocks of most games.

### Pictures from the SD card

Photographs and pictures made on a computer can be shown too. `IMAGE-DRAW` ( c-addr u x y w h -- ior ) draws a JPEG, PNG, GIF or BMP file from the SD card in a box on the screen. A picture bigger than the box is made smaller to fit, keeping its shape, and it is centred in the box. CalcForth reads the file a few rows at a time, so even a photograph from a phone, many times the size of the screen, can be shown. `IMAGE-SIZE` ( c-addr u -- w h ior ) reads a picture's width and height without drawing it:

```forth
\ Needs a picture on the SD card
S" /pictures/garden.jpg" IMAGE-SIZE THROW SWAP . .   \ → 640 480
PAGE CURSOR-OFF
S" /pictures/garden.jpg" 0 0 320 320 IMAGE-DRAW THROW
```

The 640 × 480 photograph is drawn half its size, 320 × 240, in the middle of the screen. `IMAGE-PART` ( x y w h -- ) makes the next `IMAGE-DRAW` draw only part of the picture, counted in the picture's own pixels, which is the way to look closer. This shows the top-left quarter of the photograph at its own size:

```forth
\ Needs a picture on the SD card
PAGE 0 0 320 240 IMAGE-PART S" /pictures/garden.jpg" 0 0 320 320 IMAGE-DRAW THROW
```

It works the other way too. `SAVE-BMP` ( x y w h c-addr u -- ior ) keeps a part of the screen as a BMP file, which a computer can open and `IMAGE-DRAW` can show again. This keeps the row of tiles from the last section:

```forth
\ Needs the SD card
PAGE CURSOR-OFF ROW-OF-TILES
10 100 300 16 S" tiles.bmp" SAVE-BMP THROW
```

`FLOOD` ( x y -- ) fills, in the drawing colour, the area around a point that has the same colour as the point, as a paint program's bucket does. It stops at a change of colour, so it fills shapes:

```forth
PAGE CURSOR-OFF
WHITE COLOR 160 160 80 CIRCLE  100 100 120 120 RECT
YELLOW COLOR 160 160 FLOOD
```

The yellow fills the square up to its white sides, and the space between the square and the circle stays black. The errors these words can give are in the manual: −331 for a file that is not a picture CalcForth can read, for instance, and −332 for a kind it does not draw, such as a progressive JPEG. The Pictures and Paint programs in the apps (Appendix C) are built on these words.

### Turtle graphics

*Turtle graphics*, made famous by the Logo language, draw by steering an imaginary turtle: it walks forward a number of pixels, drawing a line as it goes, and turns left or right by an angle. Pictures that would need a lot of arithmetic with x and y become simple. A turtle needs only a few words:

```forth
FVARIABLE TX  FVARIABLE TY  FVARIABLE HEADING  VARIABLE PEN
FVARIABLE NX  FVARIABLE NY
: HOME ( -- ) 160E0 TX F!  160E0 TY F!  -90E0 HEADING F!  TRUE PEN ! ;
: PENUP ( -- ) FALSE PEN ! ;
: PENDOWN ( -- ) TRUE PEN ! ;
: RIGHT ( degrees -- ) S>F HEADING F@ F+ HEADING F! ;
: LEFT ( degrees -- ) NEGATE RIGHT ;
: FORWARD ( n -- )
   S>F HEADING F@ DEG>RAD FSINCOS       \ F: n sin cos
   2 FPICK F* TX F@ F+ NX F!            \ F: n sin
   F* TY F@ F+ NY F!
   PEN @ IF TX F@ F>S TY F@ F>S NX F@ F>S NY F@ F>S LINE THEN
   NX F@ TX F!  NY F@ TY F! ;
: BACK ( n -- ) NEGATE FORWARD ;
```

The turtle's position and heading are floats, so that many small moves do not pile up rounding errors. `HOME` puts it in the middle of the screen, facing up (−90° on a screen whose y grows downwards). `FORWARD` works out the new position with `FSINCOS` ( F: r -- sin cos ), draws a line to it if the pen is down, and moves there. `FPICK` is the float stack's `PICK`.

Now shapes are easy. A polygon is a walk with equal turns, and turning a little between polygons makes a flower:

```forth
: POLYGON ( sides length -- )
   OVER 0 ?DO DUP FORWARD 360 2 PICK / RIGHT LOOP 2DROP ;
: FLOWER ( -- ) 36 0 DO 5 70 POLYGON 10 RIGHT LOOP ;
PAGE CURSOR-OFF HOME YELLOW COLOR FLOWER
```

And recursion makes a tree. Each branch draws itself, then two smaller branches at ±25°, and walks back to where it started:

```forth
: TREE ( length depth -- )
   DUP 0= IF 2DROP EXIT THEN
   DUP 4 > IF BROWN ELSE GREEN THEN COLOR
   OVER FORWARD
   25 LEFT  OVER 3 4 */ OVER 1- RECURSE
   50 RIGHT OVER 3 4 */ OVER 1- RECURSE
   25 LEFT  DROP PENUP BACK PENDOWN ;
PAGE CURSOR-OFF HOME PENUP 140 BACK PENDOWN 64 9 TREE
```

![The recursive tree, nine levels deep](images/tree.png)

*The recursive tree, nine levels deep*

Nine levels make 511 branches. The CalcForth download has `turtle.fs`, a fuller turtle with a Koch snowflake, and `mandel.fs`, which draws the Mandelbrot set.

### Exercises

1. Draw a target: five circles inside each other, alternately red and white.
2. Write `GRID-LINES ( step -- )` that covers the screen with a grid of grey lines `step` pixels apart.
3. Plot a random scatter of 1000 points in random colours. `RND` ( n -- 0..n-1 ) gives random numbers.
4. Use the turtle to draw a five-pointed star (each turn is 144°).
5. Make the ball leave a trail by not rubbing it out, and change its colour each time it bounces.
6. Write `SHOW ( c-addr u -- )` that clears the screen and draws a picture file as large as the screen allows, or prints the error code if it cannot.
7. Write `SLIDES ( -- )` that shows every picture in the folder `/pictures`, two seconds each, using `SHOW` and the words for reading a directory from Chapter 13.

## 16. Keyboard, time and games

Games need three things that ordinary programs can do without: reading the keyboard without stopping, keeping time, and a bit of chance. This chapter covers all three, then puts them together in a complete game.

### Reading keys

| Word | Stack | Meaning |
|---|---|---|
| `KEY` | ( -- char ) | wait for a key and return its code |
| `KEY?` | ( -- flag ) | is a key waiting? |
| `INKEY` | ( -- char \| 0 ) | the waiting key, or 0 if there is none |
| `WAIT-KEY` | ( -- ) | wait for any key and throw it away |
| `KEY-DOWN?` | ( key -- flag ) | is this key held down right now? |
| `EKEY` | ( -- u ) | like `KEY`, with bits for Shift, Ctrl and Alt |

`KEY` stops the program until a key is pressed, which is right for a menu or a question but wrong for a game, where the action has to carry on. `INKEY` is CalcForth's non-stop version: it returns the next key if there is one and 0 if not, so a game can check the keyboard once per frame.

`KEY-DOWN?` asks the PicoCalc's keyboard controller whether a key is being held down. It is the one to use for movement: holding an arrow key keeps a paddle moving smoothly, two keys can be held at once, and nothing piles up waiting to be read.

### Special keys

The arrow keys, function keys and editing keys all have codes, with constants to name them:

| Constants | Keys |
|---|---|
| `K-LEFT` `K-RIGHT` `K-UP` `K-DOWN` | the arrow keys |
| `K-HOME` `K-END` `K-PRIOR` `K-NEXT` | Home, End, Page Up, Page Down |
| `K-INSERT` `K-DELETE` `K-BS` | Ins, Del, Backspace |
| `K-ENTER` `K-ESC` `K-TAB` | Enter, Esc, Tab |
| `K-F1` ... `K-F12` | the function keys |

```forth
K-LEFT . K-ESC .  \ → 180 27
```

`KEY` and `INKEY` give these codes directly, so they can be compared with the constants. `EKEY` adds the modifier keys as extra bits, which `K-SHIFT-MASK`, `K-CTRL-MASK` and `K-ALT-MASK` pick out. Brk (Shift+Esc) never reaches a program as a key: it stops the program, as it always has.

This word shows the code of each key you press until you press Esc:

```forth
\ Waits for keys until you press Esc
: SHOW-KEYS ( -- ) BEGIN KEY DUP . K-ESC = UNTIL ;
SHOW-KEYS
```

### Keeping time

| Word | Stack | Meaning |
|---|---|---|
| `MS` | ( u -- ) | wait u milliseconds |
| `SECONDS` | ( u -- ) | wait u seconds |
| `TICKS` | ( -- u ) | milliseconds since start-up |
| `UTIME` | ( -- ud ) | microseconds since start-up, as a double number |

`TICKS` measures how long something takes: read it before and after, and subtract. This reaction timer waits a random time, then measures how quickly you press a key, and catches you if you press too soon:

```forth
\ Waits for a key
: REACTION ( -- )
   CR ." Get ready..."  2000 RND 1000 + MS
   KEY? IF KEY DROP CR ." Too soon!" EXIT THEN
   CR ." Now!"  TICKS  KEY DROP  TICKS SWAP -
   CR ." Your time: " . ." ms" ;
REACTION
```

The clock and the date have words of their own, which Chapter 18 describes.

### Random numbers

| Word | Stack | Meaning |
|---|---|---|
| `RND` | ( n -- 0..n-1 ) | a random number below n |
| `RANDOM` | ( -- u ) | 32 random bits |
| `FRANDOM` | ( F: -- r ) | a random float from 0 up to 1 |
| `SEED` | ( u -- ) | start the sequence from a known point |

CalcForth mixes the timer and the temperature sensor into the random numbers at start-up, so each run of a program is different. `SEED` makes a sequence repeat exactly, which helps when testing:

```forth
42 SEED 6 RND 6 RND 6 RND .S   \ → <3> 0 4 3
ABORT
```

### A game: Catch

Rocks fall from the top of the screen and you catch them with a paddle, steered with the arrow keys. Each catch scores a point and makes the rocks fall faster; three misses and the game is over. Esc stops it at any time.

```forth
\ catch.fs - catch the falling rocks
[DEFINED] -CATCH [IF] -CATCH [THEN] MARKER -CATCH

48 CONSTANT PADDLE-W
300 CONSTANT PADDLE-Y
VARIABLE PADDLE                \ x of the paddle's left end
VARIABLE ROCK-X  VARIABLE ROCK-Y  VARIABLE SPEED
VARIABLE SCORE   VARIABLE MISSES

CREATE HEARTS 153 C, 153 C, 153 C, ALIGN
: .SCORE ( -- ) WHITE COLOR  10 4 SCORE @ 0 <# # # # #> BLACK GTEXT-BG ;
: .LIVES ( -- )
   290 4 S"    " BLACK GTEXT-BG  RED COLOR  290 4 HEARTS 3 MISSES @ - GTEXT ;
: .STATUS ( -- ) .SCORE .LIVES ;
: NEW-ROCK ( -- ) 300 RND ROCK-X !  20 ROCK-Y ! ;
: ROCK ( color -- ) COLOR ROCK-X @ ROCK-Y @ 10 10 FILL-RECT ;
: BAT ( color -- ) COLOR PADDLE @ PADDLE-Y PADDLE-W 6 FILL-RECT ;
: SLIDE ( dx -- ) BLACK BAT  PADDLE @ + 0 MAX 320 PADDLE-W - MIN PADDLE ! ;
: MOVE-BAT ( -- )
   K-LEFT KEY-DOWN? IF -6 SLIDE THEN
   K-RIGHT KEY-DOWN? IF 6 SLIDE THEN
   GREEN BAT ;
: CAUGHT? ( -- flag )
   ROCK-X @ 10 + PADDLE @ >  ROCK-X @ PADDLE @ PADDLE-W + <  AND ;
: LANDED ( -- )
   CAUGHT? IF 1 SCORE +!  SPEED @ 1+ 8 MIN SPEED !  ELSE 1 MISSES +! THEN
   .STATUS NEW-ROCK ;
: FALL ( -- )
   BLACK ROCK  SPEED @ ROCK-Y +!
   ROCK-Y @ PADDLE-Y 10 - > IF LANDED THEN
   ORANGE ROCK ;
: START ( -- )
   STATUS-OFF CURSOR-OFF PAGE
   136 PADDLE !  0 SCORE !  0 MISSES !  2 SPEED !  NEW-ROCK .STATUS ;
: OVER? ( -- flag ) MISSES @ 3 =  INKEY K-ESC =  OR ;
: CATCH-GAME ( -- )
   START  BEGIN MOVE-BAT FALL 20 MS OVER? UNTIL
   WHITE COLOR 124 150 S" GAME OVER" GTEXT
   2000 MS  STATUS-ON CURSOR-ON ;
```

Type `CATCH-GAME` to play. The program follows the shape of almost every game:

- **The state lives in variables**: where the paddle and the rock are, how fast the rock falls, the score and the misses.
- **Each part of the screen has a word that draws it**, given a colour. Drawing in black rubs it out, so `BLACK ROCK` erases the rock before it moves and `ORANGE ROCK` draws it in its new place.
- **The main loop does one frame at a time**: move the paddle, move the rock, wait 20 ms, check whether the game is over. Every word in it is short enough to test on its own at the prompt.
- **The lives are hearts**, character 153, kept as a three-character string made with `C,`.

`STATUS-OFF` gives the game the whole screen, and the last line puts the status line and the cursor back afterwards.

![Catch in play: the score, two lives left, a falling rock and the paddle](images/catch.png)

*Catch in play: the score, two lives left, a falling rock and the paddle*

### Life in colour

Chapter 12's Game of Life looks better as graphics, and runs until a key is pressed. Load its words with a bigger grid, by changing the first two lines to `64 CONSTANT GRID-W` and `48 CONSTANT GRID-H`, then add these. Each cell is a 4 × 4 square on a grid of 5 pixels:

```forth
\ Needs the Game of Life words from Chapter 12
: DRAW ( -- )
   GRID-H 0 DO GRID-W 0 DO
      I J ALIVE? IF GREEN ELSE BLACK THEN COLOR
      I 5 * J 5 * 40 + 4 4 FILL-RECT
   LOOP LOOP ;
: RANDOMIZE ( -- ) GRID-SIZE 0 DO 4 RND 0= 1 AND OLD I + C! LOOP ;
: LIFE ( -- )
   PAGE CURSOR-OFF RANDOMIZE
   BEGIN DRAW STEP KEY? UNTIL
   KEY DROP CURSOR-ON PAGE ;
```

`RANDOMIZE` brings about a quarter of the cells to life. `LIFE` then draws generation after generation until you press a key. Watch the random soup settle into still blocks, blinking lines and the occasional glider.

![The Game of Life in colour, thirty generations after a random start](images/life.png)

*The Game of Life in colour, thirty generations after a random start*

### Exercises

1. Write `MENU ( -- n )` that prints three numbered choices and waits until the key 1, 2 or 3 is pressed, ignoring any other key, and returns the number.
2. Change `REACTION` to take the best of five tries.
3. Add a high score to Catch that survives from one game to the next (until the PicoCalc is switched off).
4. Make Catch harder: let the paddle shrink by 4 pixels with every 5 points.
5. Write `DICE ( -- )` that rolls two dice each time Enter is pressed, prints them and their total, and stops on Esc.

## 17. Sound

The PicoCalc has two small speakers, and CalcForth can make them beep, play tones and sound effects, play whole tunes in the background while your program carries on, play notes on eight instruments and a drum kit, and play music files from the SD card.

### Beeps and tones

`BEEP` makes a short beep. `TONE` ( freq ms -- ) plays a note of a given frequency in hertz for a number of milliseconds, and waits until it has finished:

```forth
BEEP
440 500 TONE      \ the A above middle C, for half a second
```

The speakers play square waves, the buzzy sound of early computers and video games. `VOLUME` ( 0-100 -- ) sets the loudness, which starts at 60, and `VOLUME@` reads it:

```forth
VOLUME@ .         \ → 60
```

### Sounds that keep going

`SOUND` ( freq -- ) starts a tone and returns at once; it keeps sounding until `QUIET`, or until another `SOUND` changes its pitch (`0 SOUND` also stops it). Changing the pitch quickly in a loop makes sound effects:

```forth
: SIREN ( -- )
   3 0 DO
      1200 400 DO I SOUND 3 MS 20 +LOOP
      400 1200 DO I SOUND 3 MS -20 +LOOP
   LOOP QUIET ;
: LASER ( -- ) 5 0 DO 200 2000 DO I SOUND 1 MS -60 +LOOP QUIET 40 MS LOOP ;
SIREN LASER
```

### Notes and frequencies

Each step up the musical scale, a *semitone*, multiplies the frequency by the twelfth root of 2, so twelve steps make an octave and double the frequency. With the notes numbered upwards so that note 57 is the A at 440 Hz, a few floating-point words turn a note number into a frequency:

```forth
: NOTE>HZ ( n -- hz ) 57 - S>F 12E0 F/ 2E0 FSWAP F** 440E0 F* FROUND>S ;
48 NOTE>HZ .      \ → 262
57 NOTE>HZ .      \ → 440
```

Note 48 is middle C. The numbering is the one the `N` command of the tune language below uses. A table of steps turns note numbers into a major scale:

```forth
CREATE MAJOR 0 C, 2 C, 4 C, 5 C, 7 C, 9 C, 11 C, 12 C, ALIGN
: SCALE ( n -- ) 8 0 DO DUP MAJOR I + C@ + NOTE>HZ 250 TONE LOOP DROP ;
48 SCALE
```

### Playing tunes

`PLAY` ( c-addr u -- ) plays a tune written in *Music Macro Language*, the notation that BASICs have used since the 1980s. The tune plays in the background: `PLAY` returns at once, and the music carries on while you type or while your program runs. Here is the start of Beethoven's Ode to Joy:

```forth
S" T140 O4 L4 EEFG GFED CCDE E.D8D2" PLAY
```

A tune is a string of letters, each followed by an optional number:

| Command | Meaning |
|---|---|
| `C` `D` `E` `F` `G` `A` `B` | a note; add `#` or `+` for sharp, `-` for flat |
| a number after a note | its length: 1 whole, 2 half, 4 quarter, 8 eighth, ... |
| `.` after a note | one and a half times as long (two dots: one and three quarters) |
| `R` or `P` | a rest, with a length like a note |
| `O`n | octave n; octave 4 starts at middle C |
| `>` `<` | up or down an octave |
| `L`n | the length for notes that do not give one |
| `T`n | tempo, in quarter notes per minute (120 at first) |
| `V`n | volume, 0 to 15 |
| `N`n | note number n, counting 12 to an octave, so `N48` is middle C (`N0` is a rest) |
| `MS` `MN` `ML` | staccato, normal or legato |

Spaces are ignored, so they can split a tune into bars. Every tune starts in octave 4, with quarter notes at a tempo of 120, and can be up to 1024 characters long. `PLAYING?` ( -- flag ) is true while a tune is still playing, and `QUIET` stops it. A program that wants to wait for the end of a tune can loop on `PLAYING?`:

```forth
: WAIT-MUSIC ( -- ) BEGIN PLAYING? WHILE 20 MS REPEAT ;
S" T120 O4 L4 CCGG AAG2 FFEE DDC2" PLAY WAIT-MUSIC
```

The CalcForth download includes `music.fs`, with these tunes and a few more.

### Sound in games

Because `PLAY` does not wait, it is the way to add sound effects to a game. A `TONE` in the middle of a game's main loop would freeze the action until it finished; a short tune given to `PLAY` sounds while the game carries on. These would suit the Catch game from Chapter 16:

```forth
: CATCH-SOUND ( -- ) S" T240 L32 O6 CEG" PLAY ;
: MISS-SOUND ( -- ) S" T120 L16 O3 C<G" PLAY ;
```

A new `PLAY` replaces whatever was playing before, so effects never queue up behind each other.

### Instruments

The tones and tunes so far are square waves. CalcForth also has eight instruments, each with a sound and a way of dying away of its own, and a drum kit, and it can play up to sixteen notes at once. `NOTE-ON` ( note velocity instrument -- voice ) starts a note and gives the voice playing it; `NOTE-OFF` ( voice -- ) lets it go, and it dies away as the instrument does. The notes are numbered as in MIDI, the standard that electronic instruments use: 60 is middle C and 69 the A at 440 Hz, twelve more than the numbers of the tune language's `N`. The velocity, 1 to 127, is how hard the note is struck.

| | Instrument | | Instrument |
|---|---|---|---|
| 0 | piano | 5 | square wave |
| 1 | electric piano | 6 | plucked string |
| 2 | organ | 7 | marimba |
| 3 | strings | 8 | drums |
| 4 | flute | | |

```forth
: CHORD ( instrument -- )   \ C, E and G together, for a second
   >R 60 100 R@ NOTE-ON  64 100 R@ NOTE-ON  67 100 R> NOTE-ON
   1000 MS  NOTE-OFF NOTE-OFF NOTE-OFF ;
0 CHORD  2 CHORD  6 CHORD
```

On the drums each note number is a different drum, as in General MIDI: 36 a bass drum, 38 a snare, 42 a closed hi-hat, 46 an open one and 49 a crash cymbal. A drum dies away by itself, so a beat needs no `NOTE-OFF`, and `DROP` throws the voice away:

```forth
: HIT ( note -- ) 100 8 NOTE-ON DROP ;
: BAR ( -- ) 36 HIT 42 HIT 250 MS  42 HIT 250 MS  38 HIT 42 HIT 250 MS  42 HIT 250 MS ;
: BEAT ( -- ) 4 0 DO BAR LOOP ;
BEAT
```

`NOTES-OFF` lets every note go at once, and `QUIET` silences everything, notes included. `VOICE-NOTE` ( voice -- note ) tells which note a voice is holding, or −1, which is how the Piano program in the apps lights the keys being played.

### Music from the SD card

MP3 and WAV files play straight from the SD card, a piece at a time, so they can be as long as you like. `MP3-PLAY` and `WAV-PLAY` ( c-addr u -- ior ) start one and return at once, and it plays on in the background, as a `PLAY` tune does. `STREAM-PLAYING?` is true while it plays, `STREAM-TIME` ( -- ms total-ms ) says how far it has got and how long it is, and `STREAM-STOP` (or `QUIET`) stops it. MP3 needs a Pico 2 or Pico 2 W; on a Pico, `MP3-PLAY` gives error −21, but WAV files play on every board.

```forth
\ Needs a WAV file on the SD card
: .PLAYED ( -- ) STREAM-TIME 1000 / SWAP 1000 / . ." of " . ." seconds" ;
S" /music/song.wav" WAV-PLAY THROW
3000 MS .PLAYED   \ → 3 of 196 seconds
```

ProTracker MOD files, the music of many old computer games, and MIDI files play from memory instead: the whole file is read into memory, which must stay there until the music has finished. `MOD-PLAY` and `MIDI-PLAY` ( addr u -- ior ) start them:

```forth
\ Needs a MOD file on the SD card
: LOAD-FILE ( c-addr u -- addr len )   \ a whole file, into memory from the heap
   R/O OPEN-FILE THROW >R
   R@ FILE-SIZE THROW DROP  DUP ALLOCATE THROW  SWAP
   2DUP R@ READ-FILE THROW DROP  R> CLOSE-FILE THROW ;
S" /music/tune.mod" LOAD-FILE MOD-PLAY THROW
```

`MOD-PLAYING?` and `MIDI-PLAYING?` are true while one plays; free the memory only after it has finished, or after `MOD-STOP` or `MIDI-STOP`. The heap is 48 KB on a Pico, so that is the largest song it can load this way. The Music program in the apps plays all four kinds of file, a folder at a time (Appendix C).

### Exercises

1. Play the C major scale downwards, from the C above middle C.
2. Write `CHROMATIC ( n -- )` that plays the 13 notes from note n up to the same note an octave higher, each for 150 ms.
3. Write `RANDOM-TUNE ( -- )` that plays 16 random notes from the scale of C major, in random lengths. (Random notes from a scale always sound better than random frequencies.)
4. Write "Happy Birthday" (or any tune you know) in Music Macro Language.
5. Add `CATCH-SOUND` and `MISS-SOUND` to the Catch game.
6. Write `ARPEGGIO ( note instrument -- )` that plays a note and then the notes 4, 7 and 12 semitones above it, one after another, a quarter of a second each, on an instrument.
7. Write `WAIT-STREAM ( -- )` that waits until an MP3 or WAV file has finished playing, printing how many seconds have played once a second, and stops early, with `STREAM-STOP`, if a key is pressed.

## 18. The PicoCalc's hardware

This chapter collects the words for the rest of the PicoCalc: the battery, the lights, the clock, the extra 8 MB of memory, the processor itself, the pins on the side with the serial ports, buses and PIO programs that can use them, and the settings that stay when the PicoCalc is switched off. Most of them only make sense on a real PicoCalc, so their examples say so.

### Battery and power

| Word | Stack | Meaning |
|---|---|---|
| `BATTERY` | ( -- percent ) | the battery's charge, or −1 if it is not known |
| `CHARGING?` | ( -- flag ) | is the battery charging? |
| `POWER-OFF` | ( -- ) | switch the PicoCalc off |
| `BIOS-VERSION` | ( -- n ) | the keyboard controller's firmware version: 16 for 1.6, 0 for one older than 1.6 |

The battery is looked after by the PicoCalc's keyboard controller, a small processor of its own that CalcForth talks to. `POWER-OFF` needs version 1.4 or later of its firmware, called the BIOS. The status line shows the battery level all the time, with a `+` while charging; a program can show it in its own way:

```forth
\ Needs a PicoCalc
: .BATTERY ( -- )
   BATTERY DUP 0< IF DROP ." unknown" EXIT THEN
   0 .R ." %"  CHARGING? IF ."  and charging" THEN ;
.BATTERY
```

### Lights

`BACKLIGHT` ( 0-255 -- ) sets the brightness of the screen and `KBD-BACKLIGHT` ( 0-255 -- ) the keyboard's light; `BACKLIGHT@` and `KBD-BACKLIGHT@` read them back. A dimmer screen makes the battery last longer:

```forth
\ Needs a PicoCalc
40 BACKLIGHT   0 KBD-BACKLIGHT
```

`DISPLAY` ( flag -- ) from Chapter 14 turns the screen off altogether.

### The clock

| Word | Stack | Meaning |
|---|---|---|
| `SET-TIME` | ( sec min hour day month year -- ) | set the clock to local time |
| `TIME&DATE` | ( -- sec min hour day month year ) | read it |
| `.TIME` | ( -- ) | print the date and time |
| `TZ` | ( c-addr u -- ) | your time zone, with its daylight saving time |
| `TZ@` | ( -- c-addr u ) | the zone set by `TZ` |
| `TIMEZONE` | ( minutes -- ) | a fixed offset from UTC instead |
| `TIMEZONE@` | ( -- minutes ) | the offset in use now |
| `UTC-TIME&DATE` `.UTC` | | the same as `TIME&DATE` and `.TIME`, in UTC |
| `CLOCK-SET?` | ( -- flag ) | has the clock been set since power-up? |

```forth
0 30 14 8 12 2026 SET-TIME .TIME   \ → 2026-12-08 14:30:00
```

The PicoCalc has no battery-backed clock, so the time survives `REBOOT` but not switching off. On the Pico 2 W, CalcForth sets the clock from the internet each time it joins a Wi-Fi network (Chapter 19), and all it needs to know is your time zone. `TZ` takes the zone's name, and moves to and from daylight saving time by itself; `.TIME` then shows the zone too:

```forth
S" America/New_York" TZ
.TIME   \ → 2026-12-08 09:30:00 EST
```

About sixty names are built in, from `America/Los_Angeles` to `Pacific/Auckland` (the manual lists them). For anywhere else, give the zone's rule in the form Unix uses, which a computer keeps as the last line of the zone's file in `/usr/share/zoneinfo`: `S" CET-1CEST,M3.5.0,M10.5.0/3" TZ` is Central Europe, an hour east of UTC, on summer time from the last Sunday of March to the last Sunday of October. `TIMEZONE` sets a fixed offset in minutes instead, such as `-300 TIMEZONE`. A line in `autoexec.fs` is the place for either.

Here is a clock in the large font:

```forth
\ Runs until you press a key
: CLOCK ( -- )
   2 FONT CURSOR-OFF
   BEGIN 10 9 AT-XY .TIME 200 MS KEY? UNTIL
   KEY DROP 1 FONT ;
CLOCK
```

The CalcForth download has `clock.fs`, which draws a clock face with hands.

### Inside the Pico

| Word | Stack | Meaning |
|---|---|---|
| `CPU-TEMP` | ( -- n ) | the chip's temperature in tenths of a degree Celsius |
| `CPU-MHZ` | ( -- n ) | the processor's clock speed |
| `LCD-MHZ` | ( n -- ) | the speed of the link to the screen |
| `KEYBOARD?` `SD?` | ( -- flag ) | is the keyboard controller there; is a card in? |
| `.KBD` | ( -- ) | how the conversation with the keyboard controller is going |
| `REBOOT` | ( -- ) | restart CalcForth |
| `BOOTSEL` | ( -- ) | restart into the Pico's USB loader, to install new firmware |

```forth
\ Needs a PicoCalc
: .TEMP ( -- ) CPU-TEMP 0 <# # '.' HOLD #S #> TYPE ."  C" ;
.TEMP
```

The chip's own thermometer reads a few degrees above the air around it, and is more use for spotting changes than for weather reports.

`LCD-MHZ` sets how fast CalcForth sends pixels to the screen. It starts at the panel's rated 62.5 MHz (which a Pico 2 rounds down to 37.5 MHz). Many panels work at 75 MHz, which makes graphics noticeably quicker; if the picture turns to garbage, switch off and on to go back to the default. Once you know a speed works, `OPTION LCD-SPEED` (below) keeps it.

### Eight more megabytes

The PicoCalc has an 8 MB PSRAM chip, more than thirty times the size of the dictionary. It is not part of the processor's memory, so it has words of its own, with addresses from 0 to `PSRAM-SIZE` − 1:

| Word | Stack | Meaning |
|---|---|---|
| `PSRAM-SIZE` | ( -- u ) | bytes of PSRAM, 0 if there is none |
| `.PSRAM` | ( -- ) | what CalcForth found at start-up, or why there is no PSRAM |
| `PSRAM@` `PSRAM!` | ( paddr -- x ) ( x paddr -- ) | fetch, store a cell |
| `PSRAMC@` `PSRAMC!` | ( paddr -- char ) ( char paddr -- ) | fetch, store a byte |
| `>PSRAM` | ( addr paddr u -- ) | copy u bytes from memory to PSRAM |
| `PSRAM>` | ( paddr addr u -- ) | copy u bytes from PSRAM to memory |

```forth
PSRAM-SIZE .      \ → 8388608
: FILL-PSRAM ( -- ) 100000 0 DO I 7 * I CELLS PSRAM! LOOP ;
FILL-PSRAM
12345 CELLS PSRAM@ .   \ → 86415
```

`>PSRAM` and `PSRAM>` move whole blocks, which is much quicker than a cell at a time. `PAD` is a scratch area of memory that every Forth has:

```forth
S" Hello, PSRAM" 1000 SWAP >PSRAM
1000 PAD 12 PSRAM> PAD 12 TYPE   \ → Hello, PSRAM
```

### Pins

Most of the Pico's pins belong to the PicoCalc: the screen, the SD card, the keyboard controller, the PSRAM and the speakers. The ones left for your own electronics come out on the side header J703: GP2, GP3, GP4, GP5, GP21 and GP28, with 3.3 volts and ground beside them. GP2, GP3 and GP21 are the PSRAM's until `PSRAM-OFF` lets them go, and GP28 can also read voltages. `.PINS` lists every pin and what has it.

| Word | Stack | Meaning |
|---|---|---|
| `PIN-INPUT` `PIN-OUTPUT` | ( pin -- ) | make a pin an input or an output |
| `PIN-PULLUP` `PIN-PULLDOWN` | ( pin -- ) | an input with a pull-up or pull-down resistor |
| `PIN!` | ( flag pin -- ) | set an output high or low |
| `PIN@` | ( pin -- flag ) | read a pin |
| `ADC@` | ( channel -- u ) | a 12-bit reading, 0 to 4095, from analogue channel 2 (pin 28); 4 is the thermometer |
| `LED` | ( flag -- ) | the Pico's own LED, inside the case |
| `.PINS` | ( -- ) | every pin: what uses it, and where the free ones are |

The words that set a pin up or drive it refuse a pin the PicoCalc needs, and say why:

```forth
10 PIN-OUTPUT     \ → those pins cannot do that: GP10 is used by the screen
```

This flashes an LED connected to a pin five times. The pin number here, 28, is only an example:

```forth
\ Needs an LED connected to an expansion pin
28 CONSTANT MY-PIN
: FLASH ( -- ) MY-PIN PIN-OUTPUT  5 0 DO TRUE MY-PIN PIN! 200 MS FALSE MY-PIN PIN! 200 MS LOOP ;
FLASH
```

An analogue reading is a fraction of 3.3 volts. `ADC@` channel 2 reads pin 28:

```forth
\ Needs something connected to pin 28
: .VOLTS ( -- ) 2 ADC@ 3300 4095 */ . ." mV" ;
.VOLTS
```

### Serial ports

Many devices talk over a serial line: GPS receivers, radios, other microcontrollers. `UART-OPEN` makes a serial port on two pins, transmit then receive, and gives a file id, so the file words from Chapter 13 read and write it. Any free pins will do: where the chip has no serial port of its own on them, CalcForth makes one with PIO (below).

With a wire from GP4 to GP5, a port hears what it sends:

```forth
\ Needs GP4 joined to GP5
9600 4 5 UART-OPEN THROW VALUE U
S" Hello, pins" U WRITE-LINE THROW  U FLUSH-FILE THROW
PAD 80 U READ-LINE THROW DROP PAD SWAP TYPE   \ → Hello, pins
U CLOSE-FILE THROW
```

A read waits for something to come; `UART-TIMEOUT` sets how long, and `UART-AVAILABLE` says how many bytes are waiting, so a program can look without waiting. Give the same pin twice for a one-wire port, the kind Icom's radios use for CI-V: the PicoCalc pulls the line low to send, and hears its own bytes on the way, as every device on such a line does. The pins are 3.3 volts: RS-232 and 5-volt devices need a level shifter between. The Terminal app connects to a serial port too, to use a device's console from the PicoCalc's keyboard.

### I2C, SPI, PWM and PIO

Sensors, displays and memories often speak I2C, two wires shared by many devices, each at its own address. `I2C-OPEN` takes the speed in kilohertz and the two pins, `I2C-SCAN` lists who answers, and `I2C-REG@` and `I2C-REG!` read and write a device's registers. With a memory chip at address $50:

```forth
100 4 5 I2C-OPEN  I2C-SCAN               \ → $50
$42 7 $50 I2C-REG!  7 $50 I2C-REG@ .     \ → 66
I2C-CLOSE
```

SPI is faster and uses more wires; `SPI-OPEN` and `SPI-XFER` drive it. `PWM-FREQ` and `PWM-DUTY` make a square wave on a pin, for a buzzer or an LED's brightness, and `PWM-US` gives the pulses a model servo wants. `PIN-EDGES` counts a pin's changes and `PULSE-IN` times a pulse, to the microsecond. The manual has the details of all of them.

PIO is the Pico's own: small machines beside the processor that run programs of a few instructions, each taking an exact number of clock cycles, for signals too fast or too precise for Forth to make itself. Their programs are written in an assembly language of their own, and `PIO:` assembles one:

```forth
PIO: square
.side_set 1
    nop side 1 [7]       ; 8 cycles high
    nop side 0 [7]       ; 8 cycles low
;PIO
square .PIO-CODE
\ → square: 2 instructions, side-set 1
\ →  0: B742  .wrap_target
\ →  1: A742  .wrap
```

`.PIO-CODE` shows the instructions it made. On the PicoCalc, `PIO-SM` loads the program into a machine, `PIO-SIDE-PINS` and `PIO-PINDIRS` give it a pin, `PIO-CLOCK` sets its pace, and `PIO-START` sets it going: at 1.6 MHz this one makes a 100 kHz square wave, steady whatever the processor is doing. Programs written for the Raspberry Pi SDK, such as the one that drives strings of WS2812 LEDs, can be pasted in as they are, a whole `.pio` file at a time.

### Settings that stay

The lights, the volume and the screen's speed last until the PicoCalc is switched off. `OPTION`, which works as MMBasic's does, changes a setting and keeps it in the Pico's flash memory, and CalcForth puts it back each time it starts:

```forth
\ Needs a PicoCalc
OPTION VOLUME 40          \ quieter, from now on
OPTION SCREEN-OFF 5       \ the screen's light goes off after 5 minutes without a key
OPTION LIST               \ every option, with a * by those changed
```

| Option | Values | What it does |
|---|---|---|
| `CPU-SPEED` | 48 to 250 | the processor's speed in MHz, from the next start |
| `LCD-SPEED` | 10 to 80 | the screen's speed in MHz, as `LCD-MHZ` sets it |
| `FONT` `INK` `PAPER` | 0 to 2; a colour | the font and colours the console starts with |
| `BACKLIGHT` `KBD-BACKLIGHT` | 16 to 255; 0 to 255 | the lights at start-up |
| `SCREEN-OFF` | 0 to 120 | minutes without a key before the screen's light goes off (0: never); a key brings it back |
| `STATUS-BAR` | `ON` or `OFF` | the status line at start-up |
| `VOLUME` | 0 to 100 | the loudness at start-up |
| `BAUD` `SERIAL` `USB` | a speed; `ON` or `OFF` | the serial ports of Chapter 22 |
| `TZ` | a time zone | the time zone at start-up, as `TZ` takes it |

A colour can be given by its name, `BRIGHT-YELLOW` or `NAVY` for instance, or its number in the console's palette (Chapter 14). `OPTION VOLUME DEFAULT` puts one setting back to the standard value, and `OPTION RESET` puts back all of them. A program can read a setting with `OPTION@` ( c-addr u -- n ):

```forth
\ Needs a PicoCalc
S" VOLUME" OPTION@ .      \ → 40
```

`OPTION CPU-SPEED 200` runs the processor at 200 MHz instead of its standard 125 (150 on a Pico 2). Programs run faster, nearly in step with the speed, and use more of the battery. It takes effect when CalcForth starts again, which it does at once. Not every chip can run at the highest speeds, so the first part of a start at a new speed is watched: if it fails, the PicoCalc starts again at the standard speed by itself, says so, and puts the option back. `CPU-MHZ?` ( n -- flag ) tells whether the processor can be set to a speed at all.

The Settings program in the apps (Appendix C) sets all of these from a menu.

### How fast is it?

`TIME-IT` ( xt -- ) runs a word and prints how long it took. It answers questions such as whether a change made a word faster, or whether floats are too slow for a loop:

```forth
: SPIN ( n -- ) 0 ?DO LOOP ;
1000000 ' SPIN TIME-IT
```

`TIME-IT` prints the time in milliseconds, with three decimal places. Any arguments the word needs go on the stack under the execution token, as the million does here. The CalcForth download has `bench.fs`, a set of small benchmarks.

### Exercises

1. Write `LOW-BATTERY? ( -- flag )`, true when the battery is below 15% and not charging.
2. Write a screen saver: a word that waits for keys, dims the screen after 30 seconds without one, and brightens it again at the next key.
3. Write `.UPTIME ( -- )` that prints how long the PicoCalc has been running, in hours, minutes and seconds.
4. Use PSRAM to keep a million bytes, more than the dictionary can hold, set each one to its address modulo 256, and check a few of them.
5. Time `FIB` from Chapter 6 for 20 and for 25 with `TIME-IT`. How many times slower is the second, and why?
6. Make the PicoCalc start with the largest font and bright yellow letters on blue, switch it off and on to see, then put the three settings back as they were.
7. Join GP4 to GP5 with a wire, and write `ECHO-TEST ( c-addr u -- flag )`, which sends a line out of a serial port on those pins at 115200 baud and checks that the same line comes back.

## 19. Getting online

A PicoCalc fitted with a Raspberry Pi Pico 2 W has a radio for 2.4 GHz Wi-Fi, and the CalcForth firmware for it, `calcforth-pico2w.uf2`, can join a network, set the clock from the internet, talk to other computers, fetch web pages and even serve them. This chapter gets the PicoCalc online; the next two put the connection to work.

Everything in Chapters 19 to 21 needs a Pico 2 W and that firmware. The examples were run on CalcForth's version for a computer, connected to a small test network with its own Wi-Fi access point (`CalcLab`), web, name and time servers (`test.lan`). The output shown is what that network gave. On your own network, the same words give your own answers.

### Joining a network

`WIFI-SETUP` does everything needed the first time: it looks for networks, lets you choose one, asks for the password (shown as asterisks), connects, and offers to remember the network. On the test network, choosing network 1 went like this:

```
Wi-Fi: WIFI-SETUP connects to a network
Scanning for networks...
 1 CalcLab                   -48 dBm ch6   WPA2/3
 2 Neighbours 5G             -71 dBm ch11  WPA/WPA2
 3 Coffee Shop               -80 dBm ch1   open
Network number or name (Enter cancels): 1
Password: *********
Connecting to CalcLab...
Connected, address 10.77.0.2
Connect to this network at start-up? (y/n) y
Saved in /forth/wifi.cfg (password in plain text).
```

The list is in order of signal strength, in dBm: −50 is excellent, −80 is weak. A network that is not in the list, because it does not broadcast its name, can be typed by name instead of number.

Once the settings are saved, the PicoCalc joins the network by itself at every start-up, and says so in its banner. As the message warns, the password is kept in the file as plain text, so anyone with the SD card can read it. `WIFI-FORGET` deletes the file.

The status line shows `WiFi..` while joining and `WiFi` once connected. If a network that was working goes away, because you walked out of range or the router restarted, CalcForth tries to rejoin it every 20 seconds until it comes back.

`.WIFI` shows the details of the connection:

```
Wi-Fi: connected to CalcLab, -48 dBm
Address  10.77.0.2        mask 255.255.255.0
Gateway  10.77.0.1        DNS 10.77.0.1
MAC      02:cf:04:7a:00:02  host picocalc (XX)
```

The address, gateway and name server come from the router, which hands them out by DHCP. The last line gives the radio's hardware address, the name the PicoCalc gives the router, and the country whose radio rules it follows (`XX` means the worldwide rules).

The PicoCalc works on 2.4 GHz only, like every Pico W. It joins WPA2 and WPA3 networks, and open ones, but not "enterprise" networks that ask for a user name as well as a password.

### Wi-Fi from a program

A program can join a network without asking any questions:

```forth
S" MyNetwork" S" my password" WIFI-CONNECT THROW
WIFI? .           \ → -1
```

`WIFI-CONNECT` waits for up to a minute while it joins and gets an address, and returns an ior: 0 for success, −319 if the password was wrong, −320 if the network was not found. For an open network, give an empty password, `S" "`.

| Word | Stack | Meaning |
|---|---|---|
| `WIFI-SETUP` | ( -- ) | choose a network, connect, offer to save it |
| `WIFI-SCAN` | ( -- ) | list the networks in range |
| `WIFI-CONNECT` | ( c-addr1 u1 c-addr2 u2 -- ior ) | join network 1 with password 2, and wait |
| `WIFI-JOIN` | ( c-addr1 u1 c-addr2 u2 -- ) | start joining, and return at once |
| `WIFI-WAIT` | ( ms -- flag ) | wait until connected; false if it failed or took too long |
| `WIFI?` | ( -- flag ) | connected, with an address? |
| `WIFI-STATUS` | ( -- n ) | the state of the connection, in detail |
| `.WIFI` | ( -- ) | show the connection |
| `RSSI` | ( -- n ) | the signal strength in dBm |
| `WIFI-DISCONNECT` | ( -- ) | leave the network |
| `WIFI-OFF` `WIFI-ON` | ( -- ) | power the radio down, or up |
| `WIFI-FORGET` | ( -- ) | delete the saved settings |
| `WIFI-COUNTRY` | ( c-addr u -- ) | the two-letter country code for the radio rules |
| `WIFI-HOSTNAME` | ( c-addr u -- ) | the name the PicoCalc gives the router |

`WIFI-STATUS` is 3 when connected, 2 while waiting for an address, 1 while joining and 0 when off or disconnected. Negative numbers mean the last attempt failed: −1 for a general failure, −2 when the network was not found and −3 when the password was rejected.

`WIFI-JOIN` and `WIFI-WAIT` split joining in two, so that a program can do something else while the radio works. The saved network is joined that way at start-up, which is why a program in `autoexec.fs` that needs the network should wait for it first:

```forth
5000 WIFI-WAIT .  \ → -1
```

`WIFI-COUNTRY` matters because the channels and power a radio may use differ from country to country. Set it once, for example with `S" US" WIFI-COUNTRY`, before the radio first starts; `WIFI-SETUP` saves it with the network. `WIFI-OFF` saves power when the network is not needed, and closes every connection.

### Addresses and names

An IPv4 address such as 10.0.0.23 is four bytes, and CalcForth keeps one in a single cell, with the first byte in the highest eight bits, so that it reads naturally in hexadecimal. `.IP` prints an address in the usual form, and `IP-ADDRESS` gives the PicoCalc's own:

```forth
$0A000017 .IP     \ → 10.0.0.23
IP-ADDRESS .IP    \ → 10.77.0.2
```

`RESOLVE` ( c-addr u -- ipaddr ior ) asks a name server for the address that goes with a name. A name that does not exist gives ior −311:

```forth
S" test.lan" RESOLVE . .IP     \ → 0 10.77.0.1
S" nosuch.lan" RESOLVE . DROP  \ → -311
```

`RESOLVE` also accepts an address written out in full, and converts it without asking anyone. `PING name` sends four small packets to a computer and reports how long each took to come back, which is the quickest way to check that a connection works:

```forth
PING test.lan
```

```
PING test.lan (10.77.0.1)
reply from 10.77.0.1: 0.0 ms
reply from 10.77.0.1: 0.0 ms
reply from 10.77.0.1: 0.0 ms
reply from 10.77.0.1: 0.0 ms
4 sent, 4 received
```

On the test network everything is in one computer, so the replies take no time at all. Across the internet, a few tens of milliseconds is normal.

### The time from the internet

Each time it connects, CalcForth asks a time server, `pool.ntp.org`, for the time, and sets the clock to within a few milliseconds; it asks again every six hours, and if a request fails it tries again a minute later, then after longer and longer waits. With `TZ` set (Chapter 18), `.TIME` shows local time without your ever having to set it. `NTP-SYNC` ( -- ior ) sets the clock again at once, `NTP-SERVER` ( c-addr u -- ) chooses another time server, such as one on your own network, `NTP-SERVER@` ( -- c-addr u ) tells you which one is in use, and `.NTP` shows how things stand:

```forth
NTP-SYNC .        \ → 0
.NTP
```

```
NTP server: pool.ntp.org
Last sync:  2 s ago from 162.159.200.1
Clock moved +0.004 s, round trip 23 ms
Next sync:  in 5 h 59 min
```

### When the network fails

Network words report trouble with an ior, which `THROW` turns into an error with a message. CalcForth uses these numbers:

| ior | Meaning |
|---|---|
| −310 | the network is down (not connected) |
| −311 | host not found |
| −312 | connection refused |
| −313 | connection reset |
| −314 | timed out |
| −315 | TLS handshake failed |
| −316 | certificate not trusted, or for another name |
| −317 | HTTP failure: a bad URL, a bad answer or too many redirects |
| −318 | out of network memory or connections |
| −319 | Wi-Fi password rejected |
| −320 | Wi-Fi network not found |
| −321 | Wi-Fi connection failed |
| −322 | no Wi-Fi on this board |
| −323 | connection closed |
| −324 | port already in use |
| −350 | no answer from the I2C device |
| −351 | timed out |
| −352 | in use already |
| −353 | those pins cannot do that |
| −354 | error in a PIO program |
| −360 | Bluetooth is off |
| −361 | the Bluetooth connection failed |
| −362 | the device does not offer that |
| −363 | the device refused (GATT error) |

Waiting for the network never locks up the PicoCalc: the keyboard keeps working, and Brk ends any wait with ior −28.

On a Pico 2 W, the radio uses four of the Pico's pins (23, 24, 25 and 29), so the pin words of Chapter 18 refuse them, and `ADC@` refuses channel 3. The Pico's LED is wired to the radio too; `LED` starts the radio to reach it.

### Exercises

1. Write `ONLINE ( -- )` that joins your network if the PicoCalc is not already connected, and stops with an error if that fails.
2. Write `.SIGNAL ( -- )` that prints `excellent`, `good`, `fair` or `weak` from `RSSI`, choosing your own limits.
3. Write a line for `autoexec.fs` that waits up to ten seconds for Wi-Fi and prints the time if it is connected, or `offline` if not.
4. What does `S" 192.168.1.1" RESOLVE . .IP` print, even with Wi-Fi switched off? Why?
5. Write `.HOST ( c-addr u -- )` that prints the address of a name, or `unknown host` if it cannot be found.

## 20. Talking to other computers

Programs on different computers talk to each other through *connections*. This chapter covers the two kinds the internet is built on: TCP, a reliable two-way stream of bytes, used by the web, email and almost everything else; and UDP, single messages that may or may not arrive, used where speed matters more than certainty.

### Connections are file ids

CalcForth's best trick with the network is that a TCP connection is a file id, exactly like an open file from Chapter 13. `READ-LINE`, `WRITE-LINE`, `READ-FILE`, `WRITE-FILE` and `CLOSE-FILE` all work on it, so everything you know about files works on the network too.

There are a few differences. `WRITE-LINE` ends lines with CR LF, as network protocols expect, and `READ-LINE` accepts lines ending in CR LF, LF or CR. `READ-FILE` returns as soon as some data has arrived, without waiting for the whole amount asked for. And reading 0 bytes, or `READ-LINE` returning false, means that the other end has closed the connection.

### A first conversation

`TCP-CONNECT` ( c-addr u port -- fileid ior ) connects to a port on another computer, given its name or address. Each service on a computer has a port number: 80 for the web, 443 for the secure web, 23 for telnet, and so on.

The test network has an echo service on port 7007 of `test.lan`. It says `ECHO READY` when a connection opens, and answers each line it receives with the same line in capitals. On your own network, a computer can play the part of the server with netcat: type `nc -l 7007` in a terminal on the computer, use the computer's address instead of `test.lan`, and type the server's replies yourself.

```forth
CREATE LINE 256 ALLOT
: SERVER ( -- c-addr u ) S" test.lan" ;
SERVER 7007 TCP-CONNECT THROW VALUE CONN
: GET-LINE ( -- c-addr u ) LINE 256 CONN READ-LINE THROW 0= -323 AND THROW LINE SWAP ;
GET-LINE TYPE     \ → ECHO READY
S" hello, forth" CONN WRITE-LINE THROW
GET-LINE TYPE     \ → > HELLO, FORTH
CONN CLOSE-FILE THROW
```

`GET-LINE` turns the end of the connection into an error, −323 (`connection closed`), with the trick from Chapter 5: `0= -323 AND` is −323 when `READ-LINE` found nothing and 0 when it found a line.

If nothing is listening on a port, `TCP-CONNECT` returns −312, `connection refused`:

```forth
S" test.lan" 7999 TCP-CONNECT . DROP   \ → -312
```

`SOCKET-PEER` ( fileid -- ipaddr port ) tells you who is at the other end of a connection, and `SOCKET-AVAILABLE` ( fileid -- n ) how many bytes can be read without waiting, or −1 once the other end has closed.

### Speaking HTTP by hand

The web runs on a simple text protocol, HTTP. A browser connects to a web server, sends a request line, some headers and an empty line, and the server answers with a status line, headers, an empty line and the page. A few lines of Forth can do the same. The test network's web server listens on port 8080:

```forth
S" test.lan" 8080 TCP-CONNECT THROW VALUE WEB
S" GET /hello.txt HTTP/1.0" WEB WRITE-LINE THROW
S" Host: test.lan" WEB WRITE-LINE THROW
S" " WEB WRITE-LINE THROW
: SHOW ( fileid -- ) >R BEGIN LINE 256 R@ READ-LINE THROW WHILE LINE SWAP TYPE CR REPEAT DROP R> DROP ;
WEB SHOW  WEB CLOSE-FILE THROW
```

```
HTTP/1.1 200 OK
Server: BaseHTTP/0.6 Python/3.13.18
Date: Wed, 09 Dec 2026 03:18:36 GMT
Content-Type: text/plain
Content-Length: 41

Hello from the test server
Second line
```

`HTTP/1.0` in the request asks the server to close the connection after its answer, so `SHOW` can simply read until the end. Chapter 21 has words that do all this for you, including the secure web, but it is worth seeing once how little there is to it.

### A server on the PicoCalc

The PicoCalc can accept connections as well as make them. `TCP-LISTEN` ( port -- fileid ior ) starts listening on a port, and `TCP-ACCEPT` ( fileid1 -- fileid2 ior ) waits for someone to connect and returns a new file id for that connection. This server greets each visitor and hangs up:

```forth
0 VALUE LISTENER  0 VALUE CLIENT
: VISIT ( -- )
   LISTENER TCP-ACCEPT THROW TO CLIENT
   CLIENT SOCKET-PEER DROP ." Visitor from " .IP CR
   S" Hello from the PicoCalc!" CLIENT WRITE-LINE THROW
   CLIENT CLOSE-FILE THROW ;
: VISITS ( -- ) BEGIN VISIT AGAIN ;
: SERVE ( -- )
   2323 TCP-LISTEN THROW TO LISTENER
   ." Waiting on port 2323 of " IP-ADDRESS .IP CR
   ['] VISITS CATCH  LISTENER CLOSE-FILE DROP  THROW ;
```

```forth
\ Runs until you press Brk
SERVE
```

Connect from a computer on the same network with `nc 10.77.0.2 2323` (with the PicoCalc's address from `.WIFI`), and it answers `Hello from the PicoCalc!`. On the test network, two visitors in a row gave:

```
Waiting on port 2323 of 10.77.0.2
Visitor from 10.77.0.1
Visitor from 10.77.0.1
```

The server runs until Brk, which throws −28. `CATCH` catches it, the listener is closed so that the port is free again, and `THROW` passes the interruption on. `TCP-ACCEPT?` ( fileid -- flag ) asks whether a visitor is waiting without waiting for one, so a program can serve the network and do other things in the same loop.

### Timeouts

Reading from a connection waits for data, and `TCP-ACCEPT` waits for a visitor. `SOCKET-TIMEOUT` ( ms fileid -- ) sets how long they wait before giving up with ior −314, which CalcForth reports as `network timeout`. Connections and UDP sockets start with 30 seconds, and listeners wait for ever; 0 means for ever. While a word waits, the keyboard keeps working and Brk still stops it.

### UDP

UDP sends single messages, called *datagrams*, of up to 1472 bytes, with no connection: each one is addressed separately, and nothing guarantees that it arrives, or arrives only once. It suits games, sensors that report every few seconds, and simple services that answer one question.

| Word | Stack | Meaning |
|---|---|---|
| `UDP-OPEN` | ( port -- fileid ior ) | a UDP socket on a port; 0 picks a free one |
| `UDP-SEND` | ( c-addr u ipaddr port fileid -- ior ) | send a datagram |
| `UDP-RECEIVE` | ( c-addr u fileid -- u2 ipaddr port ior ) | wait for one, and copy up to u bytes of it |

The test network has a UDP service on port 7008 that answers with the message reversed:

```forth
0 UDP-OPEN THROW VALUE UDP
S" hello" S" test.lan" RESOLVE THROW 7008 UDP UDP-SEND THROW
LINE 256 UDP UDP-RECEIVE THROW . .IP LINE SWAP TYPE   \ → 7008 10.77.0.1 udp:olleh
UDP CLOSE-FILE THROW
```

`UDP-RECEIVE` leaves the sender's address and port, so a server can reply to whoever wrote.

### SSH

Telnet, the way to log in to another computer that Chapter 22 uses, sends everything as it is typed, passwords included, for anyone on the network to read. SSH, which most computers use instead today, encrypts the whole conversation, and the computer at the other end proves who it is with a key of its own. CalcForth can log in to another computer over SSH:

| Word | Stack | Meaning |
|---|---|---|
| `SSH-OPEN` | ( c-addr u port -- fileid ior ) | connect to a computer (port 22, usually) and agree the keys for the encryption |
| `SSH-HOST-KEY` | ( fileid -- c-addr u ) | the computer's key: its type and fingerprint |
| `SSH-LOGIN` | ( pass u user u fileid -- ior ) | log in with a user name and password; −341 if they are refused |
| `SSH-SHELL` | ( cols rows term u fileid -- ior ) | start a shell, on a terminal of that size and kind |

After `SSH-SHELL` the connection is a file id like any other: what is written to it is typed to the shell, and what the shell prints comes back to be read.

```forth
\ Needs a Pico 2 W and a computer that takes SSH logins
CREATE IN 512 ALLOT
S" 192.168.1.20" 22 SSH-OPEN THROW VALUE SH
SH SSH-HOST-KEY TYPE    \ its kind and fingerprint: ssh-ed25519 SHA256:...
S" my password" S" paul" SH SSH-LOGIN THROW
53 26 S" dumb" SH SSH-SHELL THROW
S\" uptime\r" SH WRITE-FILE THROW
2000 MS  SH SOCKET-AVAILABLE 0 MAX 512 MIN IN SWAP SH READ-FILE THROW  IN SWAP TYPE
SH CLOSE-FILE THROW
```

The key is what makes SSH safe, but only if you check it. A computer shows its own fingerprint with `ssh-keygen -lf /etc/ssh/ssh_host_ed25519_key.pub`; compare the two the first time you connect, and keep the key, so that a different one next time can warn you that something is pretending to be that computer. The Terminal program in the apps does this for you, with the keys in `apps/net/known_hosts`, and shows the other computer's screen as a VT100 (Appendix C).

### Bluetooth

A Pico 2 W has Bluetooth as well as Wi-Fi. `BT-ON` starts it; `BT-SCAN` looks for devices nearby for a number of milliseconds and `.BT-FOUND` lists them, each with its address. A serial link over Bluetooth is a file id, like a TCP connection:

```forth
\ On a Pico 2 W, with a computer or a module that offers a serial port
BT-ON  5000 BT-SCAN .  .BT-FOUND
S" 12:34:56:78:9A:BC" BT-SPP-CONNECT THROW VALUE LINK
S" Hello over Bluetooth" LINK WRITE-LINE THROW
LINK CLOSE-FILE THROW
```

The address here is made up: use one from the list. The first connection pairs the two devices, and the PicoCalc shows any number the other side asks you to check. `BT-SPP-ACCEPT` waits for another device to connect instead, and `BT-BLE-ACCEPT` does the same for the Low Energy terminal apps that phones have. Bluetooth keyboards type into the console once `BT-HID-CONNECT` has connected them, gamepads give their buttons and sticks to `BT-PAD` and `BT-PAD-AXIS`, and `BT-AUDIO-CONNECT` sends the PicoCalc's sound to headphones. The manual's Bluetooth section lists every word.

### Limits

Up to 12 network connections can be open at once, sharing the 16 file ids with open files. Each costs some memory, and a secure (TLS) connection about 25 KB, which allows three or four of those at a time. Close connections when you have finished with them; `CLOSE-FILE` works on connections, listeners and UDP sockets alike.

### Exercises

1. Write `CHAT ( -- )` that connects to the echo service, then sends each line you type with `ACCEPT` and prints the answer, until you type an empty line.
2. Change `VISIT` so that the server tells each visitor which number visitor they are.
3. Write `PORT-OPEN? ( c-addr u port -- flag )` that tries to connect and reports whether anything answered, closing the connection again if one was made.
4. Make the server read one line from the visitor and send it back reversed before hanging up. (`.REVERSED` from Chapter 8 prints a string backwards; you need to send one.)
5. Write `UDP-ASK ( c-addr u -- )` that sends a message to the UDP service and prints the answer, or `no answer` if none comes within two seconds.

## 21. The web

The web is HTTP, the protocol you spoke by hand in Chapter 20. CalcForth has words that do the talking for you, including the encryption of HTTPS, so fetching a page, saving a file or loading a program from the web takes one line. This chapter covers those words, reading data from a web service, checking who you are talking to, and serving web pages from the PicoCalc.

### Looking at a page

`CURL url` shows a web page or text file on the screen. URLs start with `http://` or `https://`, and can include a port number after the name:

```forth
CURL http://test.lan:8080/hello.txt
```

```
Hello from the test server
Second line
```

If the server answers with an error, `CURL` shows its status number first, then whatever page the server sent with it:

```forth
CURL http://test.lan:8080/nothing
```

```
HTTP 404
not found
```

`CURL` follows redirects, when a server says that a page has moved, and decodes the different ways a server can send a page. Text on the web is mostly UTF-8; `CURL` shows accented letters and common punctuation correctly, and a `?` for anything the PicoCalc's fonts do not have.

### Saving and loading

`WGET url` saves a URL to a file on the SD card, named after the last part of the URL unless you give a name after it:

```forth
WGET http://test.lan:8080/hello.txt
```

```
Saved 41 bytes in hello.txt
```

`INCLUDE` accepts a URL as well as a file name, and loads Forth source straight from the web. `INCLUDED` and `REQUIRE` do too. The test server has a small program:

```forth
INCLUDE http://test.lan:8080/prog.fs   \ → prog.fs loaded over the network
NET-HELLO         \ → Hello from the network
7 NET-SQUARE .    \ → 49
```

`INCLUDE` refuses to load a page that came with an error status, so a missing file cannot be loaded as if it were a program. Loading a program from the web means running code that someone else wrote, with all the access to your PicoCalc that any program has, so only include URLs that you trust.

### Fetching from a program

`HTTP-GET` ( c-addr u -- fileid ior ) fetches a URL and leaves a file id from which the program reads the body of the answer, as from a file or a connection. `HTTP-STATUS` ( -- n ) gives the status of the last request: 200 for success, 404 for a page that does not exist, and so on.

```forth
S" http://test.lan:8080/hello.txt" HTTP-GET THROW VALUE ANSWER
HTTP-STATUS .     \ → 200
CREATE BUF 256 ALLOT
BUF 256 ANSWER READ-FILE THROW BUF SWAP TYPE   \ → Hello from the test server Second line
ANSWER CLOSE-FILE THROW
```

A request for a page that is missing still gives a file id, for the error page, so check `HTTP-STATUS` before trusting the body.

`HTTP-POST` ( c-addr1 u1 c-addr2 u2 c-addr3 u3 -- fileid ior ) sends data to a URL: body 1, of content type 2, to URL 3. It is how web forms and many web services take information in. The test server's answer just describes what it received:

```forth
S" name=forth&x=1" S" application/x-www-form-urlencoded" S" http://test.lan:8080/form"
HTTP-POST THROW VALUE REPLY
HTTP-STATUS .     \ → 201
BUF 256 REPLY READ-FILE THROW BUF SWAP TYPE   \ → got 14 bytes of application/x-www-form-urlencoded: name=forth&x=1
REPLY CLOSE-FILE THROW
```

### Data from a web service

Many web services answer in JSON, a text format of names and values in braces. The CalcForth download has `weather.fs`, which fetches the current weather for any place from Open-Meteo, a free service that needs no account. Set your position in degrees, and ask:

```forth
\ Needs weather.fs on the card
INCLUDE weather.fs
S" 38.90" S" -77.04" LOCATION WEATHER
```

On the test network, which imitates Open-Meteo, it printed:

```
Weather at 38.90, -77.04
  -3.4°C  humidity 87 %
  wind 12.2 km/h  Rain
```

The program is short and worth reading. `FETCH` reads the whole answer into a buffer with `HTTP-GET` and `READ-FILE`. A small word, `AFTER`, uses `SEARCH` from Chapter 8 to find a name such as `"temperature_2m":` inside the `"current"` part of the answer, and `>FLOAT` turns the number after it into a float. That is all the JSON reading most small programs need: when you know which names to look for, there is no need to understand the whole format.

### Secure connections and certificates

HTTPS connections, and connections made with `TLS-CONNECT` ( c-addr u port -- fileid ior ), are always encrypted with TLS 1.2. Encryption stops anyone in between from reading the conversation, but on its own it does not prove who is at the other end. For that, a web site presents a *certificate*, signed by a company the browser trusts, and the browser checks it.

CalcForth does not check certificates until you give it some to trust. `TLS-CA file` loads one or more trusted root certificates from a file on the card, in the PEM format that web browsers and operating systems use. From then on, a connection fails with ior −316 unless its certificate leads back to one of them and matches the name you connected to. Most web sites rely on a handful of roots (ISRG Root X1, for example, signs every Let's Encrypt certificate), so a small file covers a lot of the web. `TLS-CA-OFF` stops checking.

On the test network, `roots.pem` holds the certificate of the test server on port 8443 but not of the one on port 8444:

```forth
\ Needs roots.pem on the card
TLS-CA roots.pem
CURL https://test.lan:8443/hello.txt
S" https://test.lan:8444/hello.txt" HTTP-GET . DROP
```

```
1 certificate loaded
Hello from the test server
Second line
-316
```

The PicoCalc has no battery-backed clock, so CalcForth does not check the dates on certificates. Put the `TLS-CA` line in `autoexec.fs` if you want checking all the time.

### Serving web pages

With the server from Chapter 20 and a few lines of HTML, the PicoCalc becomes a web server that any browser on the network can visit. This one shows a page with the battery level and how long the PicoCalc has been running:

```forth
0 VALUE LISTENER  0 VALUE CLIENT
CREATE REQ 256 ALLOT
: SEND ( c-addr u -- ) CLIENT WRITE-FILE THROW ;
: SEND-LINE ( c-addr u -- ) CLIENT WRITE-LINE THROW ;
: N>S ( n -- c-addr u ) DUP ABS 0 <# #S ROT SIGN #> ;
: SKIP-REQUEST ( -- ) BEGIN REQ 256 CLIENT READ-LINE THROW SWAP 0<> AND 0= UNTIL ;
: PAGE-BODY ( -- )
   S" <html><body><h1>Hello from the PicoCalc</h1>" SEND
   S" <p>Battery: " SEND  BATTERY N>S SEND  S" %</p>" SEND
   S" <p>Running for " SEND  TICKS 1000 / N>S SEND  S"  seconds</p>" SEND
   S" </body></html>" SEND ;
: RESPOND ( -- )
   SKIP-REQUEST
   S" HTTP/1.0 200 OK" SEND-LINE
   S" Content-Type: text/html" SEND-LINE
   S" Connection: close" SEND-LINE
   S" " SEND-LINE
   PAGE-BODY ;
: VISIT ( -- )
   LISTENER TCP-ACCEPT THROW TO CLIENT
   ['] RESPOND CATCH DROP  CLIENT CLOSE-FILE DROP ;
: VISITS ( -- ) BEGIN VISIT AGAIN ;
: WEB-SERVER ( -- )
   80 TCP-LISTEN THROW TO LISTENER
   ." Serving http://" IP-ADDRESS .IP CR
   ['] VISITS CATCH  LISTENER CLOSE-FILE DROP  THROW ;
```

```forth
\ Runs until you press Brk
WEB-SERVER
```

Type `WEB-SERVER`, then open the address it prints in a browser. A browser sends a request line and some headers, which `SKIP-REQUEST` reads and ignores, and expects a status line, headers, an empty line and the page. `Connection: close` tells it that the page ends when the connection closes, so the program does not need to work out its length first. `VISIT` catches any error in `RESPOND`, such as a browser that hangs up early, so that one bad visit does not stop the server.

On the test network, a program on the computer fetched the page and got this:

```
<html><body><h1>Hello from the PicoCalc</h1><p>Battery: 87%</p><p>Running for 3 seconds</p></body></html>
```

A real server looks at the request line to decide which page to send. The CalcForth download's `webserver.fs` does that, and has a form that puts a message on the PicoCalc's screen.

### Exercises

1. Write `FETCH-LINES ( c-addr u -- n )` that fetches a URL and counts the lines in the answer.
2. Write `ONLINE? ( -- flag )` that is true if a web page you choose can be fetched with status 200.
3. Make the web server's page refresh itself every five seconds. (A `<meta http-equiv="refresh" content="5">` element in the page does it.)
4. Add the time to the web server's page, using `TIME&DATE` and `.##`-style formatting from Chapter 8 (sending text instead of printing it).
5. Write `POST-SCORE ( n -- )` that sends a score to a web service as `score=n` with `HTTP-POST`, and prints the status.

## 22. Working from a computer

The PicoCalc's keyboard is fine for trying things out, but for long programs a computer's keyboard and screen are hard to beat. This chapter shows four ways to work on the PicoCalc from a computer: through a USB cable, over Wi-Fi with telnet, by loading programs from the computer's disk across the network, and by running CalcForth on the computer itself. It ends with installing new firmware.

### The serial console

Everything CalcForth prints also goes out of the PicoCalc's USB-C port, as a serial line at 115200 baud (8 data bits, no parity, 1 stop bit), and out of the Pico's own USB port, as a USB serial device. Whatever arrives from either is treated exactly like typing on the keyboard. Connect a computer and run a terminal program, and you can use CalcForth from the computer's keyboard and screen, with the line editor and the screen editor working as usual. Arrow keys, function keys and the rest arrive as the escape sequences terminals send, and CalcForth understands them.

On Linux or a Mac, the terminal program can be `screen`, `tio` or `picocom`. On a Mac the USB-C port appears as `/dev/cu.usbserial-` followed by a number (or `/dev/cu.wchusbserial...` with the chip maker's driver) and the Pico's own port as `/dev/cu.usbmodem...`; on Linux they are usually `/dev/ttyUSB0` and `/dev/ttyACM0`:

```
screen /dev/ttyACM0 115200
```

A terminal that opens the Pico's own port is greeted with a line from CalcForth; on either port, press Enter for the `ok` prompt.

On Windows, PuTTY or Windows Terminal can open the COM port that appears when the PicoCalc is plugged in.

| Word | Stack | Meaning |
|---|---|---|
| `SERIAL-ON` `SERIAL-OFF` | ( -- ) | copy output to the serial ports, or stop |
| `BAUD` | ( u -- ) | the speed of the USB-C serial port |
| `USB-ON` `USB-OFF` | ( -- ) | copy output to the Pico's USB port, or stop |
| `USB?` | ( -- flag ) | is a computer connected to the Pico's USB port? |

The graphics characters of Chapter 14 are sent as UTF-8, and the console's colours as ANSI escape sequences, so a modern terminal shows them as they look on the PicoCalc.

A quick way to move a short program across is to paste it into the terminal: CalcForth reads it line by line, as if typed, and a line that takes a while to run holds the rest back until it has finished. For longer programs, the methods below are better.

### Telnet over Wi-Fi

On a Pico 2 W, `TELNET-ON` lets any computer on the same network use the PicoCalc's console with a telnet program, with no cable at all. Everything on the PicoCalc's screen goes to the telnet client too, and what it types arrives as keystrokes, so the line editor and the screen editor work remotely. The status line shows `WiFi+T` while a client is connected, and only one can be connected at a time.

Telnet is not encrypted, so anyone on the same network could watch the session. Set a password first, and only use telnet on networks you trust:

```forth
S" secret" TELNET-PASSWORD
TELNET-ON
```

Then, on the computer, `telnet 10.77.0.2` (with the PicoCalc's address from `.WIFI`). On the test network, the session went like this, with the password typed but not shown:

```
CalcForth
Password:
Connected to CalcForth.  Close your telnet client to leave.
2 3 + . 5  ok
```

`TELNET-OFF` stops it and disconnects the client. To have telnet ready whenever the PicoCalc starts, put the password and `TELNET-ON` in `autoexec.fs`; `TELNET-ON` waits for the Wi-Fi connection by itself.

### Loading programs from the computer

The editor on the computer is the one you know best, so why not keep your programs there? Any computer can serve a folder over the web. With Python installed, this command serves the folder it is run in:

```
python3 -m http.server 8000
```

The PicoCalc can then load a program straight from the computer's disk with `INCLUDE`, or copy it to its SD card with `WGET`. On the test network, the computer is `test.lan`, and the folder held a file called `shout.fs`:

```forth
INCLUDE http://test.lan:8000/shout.fs
SHOUT             \ → HELLO FROM THE COMPUTER!
```

The cycle of editing on the computer, saving, and loading on the PicoCalc with one line from its history (the Up key brings it back) is quick and comfortable. When the program is finished, `WGET` puts a copy on the SD card so that it no longer needs the computer.

### CalcForth on the computer

CalcForth also runs on Linux, as an ordinary program built from the same source code as the firmware. Its screen is simulated, so graphics programs work and can be saved as pictures. It is a convenient way to try out a program, run long tests, or keep writing Forth while the PicoCalc is charging. Every example in this book was checked with it.

To build it, you need the CalcForth source code, a C compiler and `make`:

```
make host
build/host/calcforth
```

`build/host/calcforth` on its own starts an interactive session in the terminal, with line editing. Given file names, it loads them first; `-q` leaves out the banner, `-s shot.png` saves the simulated screen as a picture when it finishes, and `-z 2` makes that picture twice the size. The word `SCREENSHOT name.png` saves the screen at any moment. The screenshots in this book were made that way.

`make host-net` builds a version with the network code (it needs the Raspberry Pi Pico SDK, for the network libraries the firmware uses). It runs as root on Linux and talks to the computer through a virtual network link. It is how the networking chapters were tested, against the test network described in Chapter 19.

### Installing new firmware

New versions of CalcForth come as UF2 files, one for each kind of Pico:

| File | For |
|---|---|
| `calcforth-pico.uf2` | the original Pico (RP2040), without networking |
| `calcforth-pico2.uf2` | the Pico 2 (RP2350); also runs on a Pico 2 W, without Wi-Fi |
| `calcforth-pico2w.uf2` | the Pico 2 W, with everything including networking |

There are two ways to install one. If your PicoCalc's SD card has the UF2 boot loader that comes on recent PicoCalc cards, copy the file to the card's `/pico1-apps` folder (for the original Pico) or `/pico2-apps` folder (for a Pico 2 or 2 W), and choose it from the loader's menu. Otherwise, connect the Pico's own USB port to a computer and type `BOOTSEL`: the Pico restarts as a USB drive called `RPI-RP2` or `RP2350`, and copying the UF2 file onto that drive installs it. (Holding the Pico's BOOTSEL button while plugging in its USB cable does the same, if CalcForth is not running.) Your files on the SD card are not touched.

### Exercises

1. Connect the PicoCalc to a computer with a USB cable and use it from a terminal program. Does the screen editor work?
2. Add `TELNET-ON` and a password to your `autoexec.fs`, so that the PicoCalc is always ready for a telnet session.
3. Serve a folder from your computer and load a program from it with `INCLUDE`. Change the program on the computer and load it again.
4. Write `GET-PROG ( -- )` that fetches a file called `prog.fs` from your computer with `WGET` and then loads the copy from the SD card.

## Appendix A. Quick reference

This appendix gathers the words of this book in one place, by subject, with the chapter that explains each group. CalcForth has more than six hundred words, including the whole Forth-2012 standard; `WORDS` lists them all, `APROPOS` finds them by name, and the CalcForth manual describes every word beyond the standard.

### Stack comments

| Name | Meaning |
|---|---|
| `n` `u` | signed, unsigned number |
| `x` | any cell |
| `d` `ud` | double number, unsigned double |
| `flag` | true (−1) or false (0) |
| `char` or `c` | character code |
| `addr` `c-addr` | address; address of characters |
| `c-addr u` | a string |
| `xt` | execution token |
| `fileid` `ior` | file or connection; I/O result (0 = success) |
| `F: r` | on the float stack |
| `R: x` | on the return stack |

### The Forth language

| Subject | Words | Chapter |
|---|---|---|
| Stack | `DUP` `DROP` `SWAP` `OVER` `ROT` `-ROT` `NIP` `TUCK` `2DUP` `2DROP` `2SWAP` `2OVER` `PICK` `ROLL` `DEPTH` `?DUP` `.S` | 2 |
| Arithmetic | `+` `-` `*` `/` `MOD` `/MOD` `*/` `*/MOD` `NEGATE` `ABS` `MAX` `MIN` `1+` `1-` `2*` `2/` `CLAMP` | 3 |
| Division | `FM/MOD` `SM/REM` `UM/MOD` | 3 |
| Double numbers | `D+` `D-` `D.` `D.R` `DNEGATE` `DABS` `M*` `M+` `M*/` `S>D` `D>S` `UM*` | 3 |
| Bases | `BASE` `DECIMAL` `HEX` `BINARY` `OCTAL` `H.` `BIN.` `DEC.`; prefixes `$` `0x` `%` `#` `'c'` | 3 |
| Bits | `AND` `OR` `XOR` `INVERT` `LSHIFT` `RSHIFT` `ARSHIFT` | 3 |
| Printing numbers | `.` `U.` `.R` `U.R` `<#` `#` `#S` `HOLD` `SIGN` `#>` | 3, 8 |
| Comparisons | `=` `<>` `<` `>` `<=` `>=` `0=` `0<>` `0<` `0>` `U<` `U>` `WITHIN` `TRUE` `FALSE` | 5 |
| Decisions | `IF` `ELSE` `THEN` `CASE` `OF` `ENDOF` `ENDCASE` `EXIT` | 5 |
| Loops | `DO` `?DO` `LOOP` `+LOOP` `I` `J` `K` `LEAVE` `UNLOOP` `BEGIN` `UNTIL` `WHILE` `REPEAT` `AGAIN` `RECURSE` | 6 |
| Definitions | `:` `;` `(` `\` `SEE` `MARKER` `FORGET` | 4 |
| Return stack | `>R` `R>` `R@` | 4 |
| Data | `VARIABLE` `CONSTANT` `VALUE` `TO` `+TO` `2VARIABLE` `2CONSTANT` `2VALUE` `@` `!` `+!` `?` `2@` `2!` | 7 |
| Memory | `CREATE` `ALLOT` `,` `C,` `HERE` `CELLS` `CELL` `CHARS` `ALIGN` `BUFFER:` `C@` `C!` `W@` `W!` `FILL` `ERASE` `MOVE` `DUMP` `UNUSED` `.FREE` | 7 |
| Characters | `EMIT` `KEY` `CHAR` `[CHAR]` `BL` `SPACE` `SPACES` `CR` `PAGE` | 8 |
| Strings | `S"` `S\"` `."` `.(` `TYPE` `COUNT` `/STRING` `-TRAILING` `COMPARE` `SEARCH` `S=` `S=I` `UPPER` `LOWER` `PLACE` `+PLACE` `BOUNDS` `ACCEPT` `PAD` | 8 |
| Execution tokens | `'` `[']` `EXECUTE` `:NONAME` `DEFER` `IS` `TIMES` | 9 |
| Defining words | `CREATE` `DOES>` | 9 |
| Structures | `BEGIN-STRUCTURE` `END-STRUCTURE` `FIELD:` `CFIELD:` `WFIELD:` `+FIELD` | 9 |
| Compiling | `IMMEDIATE` `POSTPONE` `[` `]` `LITERAL` `EVALUATE` | 9 |
| Floating point | `F+` `F-` `F*` `F/` `F.` `FS.` `FE.` `F.R` `FSQRT` `F**` `FSIN` `FCOS` `FTAN` `FATAN2` `FSINCOS` `FEXP` `FLN` `FLOG` `PI` `DEG>RAD` `RAD>DEG` `FHYPOT` `S>F` `F>S` `FROUND>S` `FLOOR` `FROUND` `FDUP` `FDROP` `FSWAP` `FOVER` `FPICK` `F@` `F!` `FVARIABLE` `FCONSTANT` `FVALUE` `PRECISION` `SET-PRECISION` | 10 |
| Locals | `{: a b \| c -- d :}` `TO` `+TO` | 11 |
| Errors | `THROW` `CATCH` `ABORT` `ABORT"` `ERROR$` | 11 |
| Word lists | `ORDER` `VOCABULARY` `ALSO` `PREVIOUS` `ONLY` `FORTH` `DEFINITIONS` `WORDLIST` `GET-ORDER` `SET-ORDER` | 12 |
| Heap | `ALLOCATE` `FREE` `RESIZE` `HEAP-UNUSED` | 12 |
| Conditional compiling | `[IF]` `[ELSE]` `[THEN]` `[DEFINED]` `[UNDEFINED]` | 12 |

### The PicoCalc

| Subject | Words | Chapter |
|---|---|---|
| Shell | `LS` `DIR` `CD` `PWD` `MKDIR` `RMDIR` `RM` `MV` `CP` `CAT` `DF` | 13 |
| Loading and editing | `INCLUDE` `INCLUDED` `REQUIRE` `EDIT` `ED` | 13 |
| Files | `OPEN-FILE` `CREATE-FILE` `CLOSE-FILE` `READ-LINE` `WRITE-LINE` `READ-FILE` `WRITE-FILE` `FILE-SIZE` `REPOSITION-FILE` `DELETE-FILE` `RENAME-FILE` `FILE-EXISTS?` `R/O` `W/O` `R/W` | 13 |
| Directories | `DIR-OPEN` `DIR-READ` `DIR-INFO` `DIR-CLOSE` | 13 |
| Blocks | `BLOCK` `BUFFER` `UPDATE` `FLUSH` `LIST` `LOAD` `THRU` `USE` | 13 |
| Console | `FONT` `COLS` `ROWS` `CHAR-SIZE` `AT-XY` `AT-XY?` `?CR` `INK` `PAPER` `PALETTE!` `PALETTE@` `CURSOR-ON` `CURSOR-OFF` `STATUS-ON` `STATUS-OFF` `STATUS-UPDATE` `REDRAW` `DISPLAY` `OUT` `TERMINAL-MODE` `TERMINAL-KEY` | 14 |
| Graphics | `RGB` `COLOR` `COLOR@` `PLOT` `PIXEL` `PIXEL@` `LINE` `RECT` `FILL-RECT` `CIRCLE` `FILL-CIRCLE` `ELLIPSE` `FILL-ELLIPSE` `TRIANGLE` `FILL-TRIANGLE` `FILL-SCREEN` `BLIT` `GTEXT` `GTEXT-BG` `FLOOD` | 15 |
| Pictures | `IMAGE-DRAW` `IMAGE-SIZE` `IMAGE-PART` `SAVE-BMP` | 15 |
| Keyboard | `KEY` `KEY?` `INKEY` `EKEY` `WAIT-KEY` `KEY-DOWN?` and the `K-` constants | 16 |
| Time | `MS` `SECONDS` `TICKS` `UTIME` `TIME&DATE` `SET-TIME` `.TIME` `TZ` `TZ@` `TIMEZONE` `TIMEZONE@` `UTC-TIME&DATE` `.UTC` `CLOCK-SET?` `TIME-IT` | 16, 18 |
| Random numbers | `RND` `RANDOM` `FRANDOM` `SEED` | 16 |
| Sound | `BEEP` `TONE` `SOUND` `QUIET` `VOLUME` `VOLUME@` `PLAY` `PLAYING?` | 17 |
| Instruments | `NOTE-ON` `NOTE-OFF` `NOTES-OFF` `VOICE-NOTE` | 17 |
| Music files | `MP3-PLAY` `WAV-PLAY` `STREAM-PLAYING?` `STREAM-TIME` `STREAM-STOP` `MOD-PLAY` `MOD-PLAYING?` `MOD-STOP` `MIDI-PLAY` `MIDI-PLAYING?` `MIDI-STOP` | 17 |
| Power | `BATTERY` `CHARGING?` `POWER-OFF` `BIOS-VERSION` `BACKLIGHT` `KBD-BACKLIGHT` | 18 |
| The Pico | `CPU-TEMP` `CPU-MHZ` `CPU-MHZ?` `LCD-MHZ` `KEYBOARD?` `.KBD` `SD?` `REBOOT` `BOOTSEL` | 18 |
| Settings | `OPTION` (`OPTION LIST`, `OPTION RESET`) `OPTION@` | 18 |
| PSRAM | `PSRAM-SIZE` `.PSRAM` `PSRAM@` `PSRAM!` `PSRAMC@` `PSRAMC!` `>PSRAM` `PSRAM>` | 18 |
| Pins | `PIN-INPUT` `PIN-OUTPUT` `PIN-PULLUP` `PIN-PULLDOWN` `PIN!` `PIN@` `ADC@` `LED` `.PINS` | 18 |
| Serial ports | `UART-OPEN` `UART-TIMEOUT` `UART-AVAILABLE`, and the file words | 18 |
| Buses and signals | `I2C-OPEN` `I2C-SCAN` `I2C-REG@` `I2C-REG!` `I2C-CLOSE` `SPI-OPEN` `SPI-XFER` `PWM-FREQ` `PWM-DUTY` `PWM-US` `PIN-EDGES` `PULSE-IN` | 18 |
| PIO | `PIO:` `.PIO-CODE` `PIO-SM` `PIO-SIDE-PINS` `PIO-PINDIRS` `PIO-CLOCK` `PIO-START` | 18 |
| Serial and USB | `SERIAL-ON` `SERIAL-OFF` `BAUD` `USB-ON` `USB-OFF` `USB?` | 22 |

### The Pico 2 W

| Subject | Words | Chapter |
|---|---|---|
| Wi-Fi | `WIFI-SETUP` `WIFI-SCAN` `WIFI-CONNECT` `WIFI-JOIN` `WIFI-WAIT` `WIFI?` `WIFI-STATUS` `.WIFI` `RSSI` `WIFI-DISCONNECT` `WIFI-ON` `WIFI-OFF` `WIFI-FORGET` `WIFI-COUNTRY` `WIFI-HOSTNAME` | 19 |
| Addresses | `IP-ADDRESS` `.IP` `RESOLVE` `PING` | 19 |
| Time | `NTP-SYNC` `NTP-SERVER` `NTP-SERVER@` `.NTP` | 19 |
| Connections | `TCP-CONNECT` `TLS-CONNECT` `TCP-LISTEN` `TCP-ACCEPT` `TCP-ACCEPT?` `SOCKET-PEER` `SOCKET-AVAILABLE` `SOCKET-TIMEOUT` `UDP-OPEN` `UDP-SEND` `UDP-RECEIVE` | 20 |
| SSH | `SSH-OPEN` `SSH-HOST-KEY` `SSH-LOGIN` `SSH-SHELL` | 20 |
| The web | `CURL` `WGET` `HTTP-GET` `HTTP-POST` `HTTP-STATUS` `TLS-CA` `TLS-CA-OFF`, and `INCLUDE` with a URL | 21 |
| Remote console | `TELNET-ON` `TELNET-OFF` `TELNET-PASSWORD` | 22 |
| Bluetooth | `BT-ON` `BT-SCAN` `.BT-FOUND` `BT-SPP-CONNECT` `BT-SPP-ACCEPT` `BT-BLE-ACCEPT` `BT-HID-CONNECT` `BT-PAD` `BT-PAD-AXIS` `BT-AUDIO-CONNECT` | 20 |

### Error codes

The standard errors that CalcForth programs meet most often:

| Code | Message |
|---|---|
| −1 | aborted (`ABORT`) |
| −2 | the message given to `ABORT"` |
| −3, −4 | stack overflow, stack underflow |
| −5, −6 | return stack overflow, return stack underflow |
| −8 | dictionary overflow |
| −9 | invalid memory address |
| −10 | division by zero |
| −13 | undefined word, or not in the search order |
| −14 | interpreting a compile-only word |
| −21 | unsupported operation |
| −22 | control structure mismatch |
| −25 | return stack imbalance |
| −28 | user interrupt (Brk) |
| −37, −38 | file I/O exception, non-existent file |
| −44, −45 | floating-point stack overflow, underflow |
| −59 | `ALLOCATE` failed |

And CalcForth's own:

| Code | Message |
|---|---|
| −300 | no SD card |
| −310 | network is down |
| −311 | host not found |
| −312 | connection refused |
| −313 | connection reset |
| −314 | network timeout |
| −315 | TLS handshake failed |
| −316 | certificate not trusted |
| −317 | HTTP request failed |
| −318 | out of network memory |
| −319 | Wi-Fi password rejected |
| −320 | Wi-Fi network not found |
| −321 | Wi-Fi connection failed |
| −322 | no Wi-Fi on this board |
| −323 | connection closed |
| −324 | port already in use |

### Memory

| | Pico (RP2040) | Pico 2 (RP2350) | Pico 2 W |
|---|---|---|---|
| Dictionary | 112 KB | 256 KB | 192 KB |
| Heap for `ALLOCATE` | 48 KB | 128 KB | 64 KB |
| PSRAM | 8 MB | 8 MB | 8 MB |
| Stacks, in cells | data 512, return 512, float 64 | the same | the same |

On the Pico 2 W, the network and its encryption take about 130 KB of memory, which is why its dictionary and heap are smaller.

### The PicoCalc's own pins

These pins are used by the PicoCalc itself, and must be left alone:

| Device | Pins |
|---|---|
| Screen (SPI1) | GP10 to GP15 |
| SD card (SPI0) | GP16 to GP19, GP22 |
| Keyboard and battery controller (I2C1) | GP6, GP7 |
| PSRAM | GP2, GP3, GP20, GP21 |
| Speakers | GP26, GP27 |
| Serial console (UART0) | GP0, GP1 |
| Wi-Fi on the Pico 2 W | GP23, GP24, GP25, GP29 |

## Appendix B. Answers to the exercises

These are not the only answers. In Forth there are usually several good ways to write a word, and if yours works and you can read it a week later, it is a good one. Every answer here was run, like the examples in the chapters, and the answers to Chapters 19 to 22 were run on the test network described in Chapter 19.

### Chapter 1

**1.** Add first, then multiply:

```forth
17 25 + 3 * .     \ → 126
```

**2.** It prints `3`. The number that goes on first is the left-hand side of the subtraction, so `5 2 -` means 5 − 2. To get −3, write `2 5 - .`.

**3.** `APROPOS FILE` lists them: `OPEN-FILE`, `READ-FILE`, `FILE-SIZE`, `EDIT-FILE` and a dozen more.

### Chapter 2

**1.** Work out each bracket, then multiply:

```forth
4 5 + 6 2 - * .   \ → 36
```

**2.** `<3> 3 1 2`. Two `ROT`s move the top item down to third place, which is what `-ROT` does.

```forth
1 2 3 ROT ROT .S  \ → <3> 3 1 2
ABORT
```

**3.** `OVER OVER` (each `OVER` copies the item below the top).

**4.** `SWAP ROT` works: `1 2 3` becomes `1 3 2` and then `3 2 1`. So does `-ROT SWAP`.

```forth
1 2 3 SWAP ROT .S \ → <3> 3 2 1
ABORT
```

**5.** Keep two copies of x, square one, and add:

```forth
5 DUP DUP * + .   \ → 30
```

### Chapter 3

**1.** Subtract first, then scale by 5/9:

```forth
100 32 - 5 9 */ .     \ → 37
```

The exact answer is 37.8, and `*/` drops the fraction. To round to the nearest whole number instead, add half the divisor before dividing:

```forth
100 32 - 5 * 4 + 9 / .   \ → 38
```

**2.** 3E8 and 1111101000:

```forth
1000 H. 1000 BIN.     \ → 3E8 1111101000
```

**3.** The circumference is π times the diameter:

```forth
250 355 113 */ .      \ → 785
```

**4.** `/` rounds towards zero. `FM/MOD` rounds down; `NIP` drops the remainder:

```forth
-7 S>D 2 FM/MOD NIP . \ → -4
```

**5.** The answer is too big for one cell, so finish with `M*`:

```forth
100 365 * 86400 M* D. \ → 3153600000
```

### Chapter 4

**1.** Add, then halve:

```forth
: AVERAGE ( a b -- avg ) + 2 / ;
7 9 AVERAGE .         \ → 8
```

**2.** The same steps as in Chapter 3, with a name:

```forth
: F>C ( fahrenheit -- celsius ) 32 - 5 9 */ ;
212 F>C .             \ → 100
```

**3.** A week is seven days:

```forth
: MINUTES ( n -- seconds ) 60 * ;
: HOURS ( n -- seconds ) 60 * MINUTES ;
: DAYS ( n -- seconds ) 24 * HOURS ;
: WEEKS ( n -- seconds ) 7 * DAYS ;
1 WEEKS .             \ → 604800
```

**4.** Split off the seconds first, then the minutes; the hours are what is left:

```forth
: .HMS ( seconds -- ) 60 /MOD 60 /MOD . ." h " . ." min " . ." s" ;
3725 .HMS             \ → 1 h 2 min 5 s
```

**5.** No. `HOURS` was compiled with the old `MINUTES` and keeps using it, so `2 HOURS .` still prints 7200. Only words defined after the new `MINUTES` use it.

```forth
: MINUTES ( n -- seconds ) 100 * ;
2 HOURS .             \ → 7200
```

### Chapter 5

**1.** Keep the bigger one with `NIP` or `DROP`:

```forth
: .BIGGER ( a b -- ) 2DUP < IF NIP ELSE DROP THEN . ;
3 8 .BIGGER           \ → 8
9 2 .BIGGER           \ → 9
```

**2.** Test the rarest case first and leave as soon as the answer is known:

```forth
: LEAP? ( year -- flag )
   DUP 400 MOD 0= IF DROP TRUE EXIT THEN
   DUP 100 MOD 0= IF DROP FALSE EXIT THEN
   4 MOD 0= ;
1900 LEAP? .          \ → 0
2000 LEAP? .          \ → -1
2024 LEAP? .          \ → -1
```

**3.** A chain of tests with `EXIT`:

```forth
: .SIZE ( n -- )
   DUP 10 < IF DROP ." small" EXIT THEN
   100 < IF ." medium" EXIT THEN
   ." large" ;
7 .SIZE               \ → small
500 .SIZE             \ → large
```

**4.** Most months have 31 days, so that is the default. It goes under the month number with `SWAP`, because `ENDCASE` drops the top item:

```forth
: DAYS-IN ( month -- n )
   CASE
     2 OF 28 ENDOF
     4 OF 30 ENDOF
     6 OF 30 ENDOF
     9 OF 30 ENDOF
     11 OF 30 ENDOF
     31 SWAP
   ENDCASE ;
2 DAYS-IN .           \ → 28
9 DAYS-IN .           \ → 30
12 DAYS-IN .          \ → 31
```

**5.** Subtract one flag from the other. For a positive number `0<` gives 0 and `0>` gives −1, and 0 − (−1) is 1:

```forth
: SGN ( n -- -1|0|1 ) DUP 0< SWAP 0> - ;
-5 SGN . 0 SGN . 42 SGN .   \ → -1 0 1
```

### Chapter 6

**1.** `SQUARES` is in the chapter; cubes need one more multiplication:

```forth
: SQUARES ( n -- ) 1+ 1 DO I DUP * . LOOP ;
: CUBES ( n -- ) 1+ 1 DO I DUP DUP * * . LOOP ;
10 SQUARES            \ → 1 4 9 16 25 36 49 64 81 100
10 CUBES              \ → 1 8 27 64 125 216 343 512 729 1000
```

**2.** Keep the sum under the loop and add each index to it:

```forth
: SUM-TO ( n -- sum ) 0 SWAP 1+ 1 ?DO I + LOOP ;
100 SUM-TO .          \ → 5050
```

**3.** Start from 1 and multiply by the base `exp` times:

```forth
: POWER ( base exp -- n ) 1 SWAP 0 ?DO OVER * LOOP NIP ;
2 10 POWER .          \ → 1024
```

**4.** Try every number from 1 to n:

```forth
: .DIVISORS ( n -- ) DUP 1+ 1 DO DUP I MOD 0= IF I . THEN LOOP DROP ;
28 .DIVISORS          \ → 1 2 4 7 14 28
```

**5.** A number is prime if its smallest factor is the number itself, using `SMALLEST-FACTOR` from the chapter:

```forth
: SMALLEST-FACTOR ( n -- d )
   DUP 2 ?DO DUP I MOD 0= IF DROP I UNLOOP EXIT THEN LOOP ;
: PRIME? ( n -- flag ) DUP 2 < IF DROP FALSE EXIT THEN DUP SMALLEST-FACTOR = ;
: PRIMES ( n -- ) 2 ?DO I PRIME? IF I . THEN LOOP ;
50 PRIMES             \ → 2 3 5 7 11 13 17 19 23 29 31 37 41 43 47
```

**6.** Numbers below 2 are their own answer; everything else calls `FIB` twice:

```forth
: FIB ( n -- f ) DUP 2 < IF EXIT THEN DUP 1- RECURSE SWAP 2 - RECURSE + ;
20 FIB .              \ → 6765
```

This gets slow for bigger numbers, because it works out the same smaller values again and again: `20 FIB` already makes more than 20,000 calls, and `30 FIB` more than two and a half million. A loop that keeps the last two values is much faster.

### Chapter 7

**1.** `+!` does the counting and `?` the printing:

```forth
VARIABLE CLICKS
: CLICK ( -- ) 1 CLICKS +! ;
: .CLICKS ( -- ) CLICKS ? ;
CLICK CLICK CLICK .CLICKS   \ → 3
```

**2.** One loop stores the squares and another prints them:

```forth
CREATE SQ-TABLE 10 CELLS ALLOT
: SQUARE# ( n -- addr ) CELLS SQ-TABLE + ;
: FILL-SQUARES ( -- ) 10 0 DO I DUP * I SQUARE# ! LOOP ;
: .SQUARES ( -- ) 10 0 DO I SQUARE# ? LOOP ;
FILL-SQUARES .SQUARES       \ → 0 1 4 9 16 25 36 49 64 81
```

**3.** Start with the first cell as the largest so far, and compare it with each of the others:

```forth
: ARRAY-MAX ( addr n -- max )
   OVER @ -ROT                \ max addr n
   1 ?DO DUP I CELLS + @ ROT MAX SWAP LOOP DROP ;
CREATE DATA 5 , 12 , 3 , 99 , 42 ,
DATA 5 ARRAY-MAX .          \ → 99
```

**4.** Fetch both numbers, then store each at the other address:

```forth
: SWAP-VARS ( addr1 addr2 -- ) 2DUP @ SWAP @ ROT ! SWAP ! ;
VARIABLE LEFT  VARIABLE RIGHT
1 LEFT !  2 RIGHT !
LEFT RIGHT SWAP-VARS  LEFT ? RIGHT ?   \ → 2 1
```

**5.** `MAX` makes the decision:

```forth
0 VALUE BEST
: RECORD ( score -- ) BEST MAX TO BEST ;
70 RECORD 95 RECORD 80 RECORD BEST .   \ → 95
```

### Chapter 8

**1.** Loop from the code for A up to the code for Z:

```forth
: ALPHABET ( -- ) 'Z' 1+ 'A' DO I EMIT LOOP ;
ALPHABET              \ → ABCDEFGHIJKLMNOPQRSTUVWXYZ
```

**2.** Keep the character and the count under the loop:

```forth
: COUNT-CHAR ( c-addr u char -- n ) 0 2SWAP BOUNDS ?DO OVER I C@ = IF 1+ THEN LOOP NIP ;
S" banana" 'a' COUNT-CHAR .   \ → 3
```

**3.** Compare the first and last characters, then shorten the string at both ends:

```forth
: PALINDROME? ( c-addr u -- flag )
   BEGIN DUP 1 > WHILE
      OVER C@ >R  2DUP + 1- C@  R> <> IF 2DROP FALSE EXIT THEN
      1 /STRING 1-
   REPEAT 2DROP TRUE ;
S" racecar" PALINDROME? .     \ → -1
S" rocket" PALINDROME? .      \ → 0
```

**4.** Split the seconds as in Chapter 4, and print each part with `.##` from this chapter:

```forth
: .## ( n -- ) 0 <# # # #> TYPE ;
: .TIMER ( seconds -- ) 60 /MOD 60 /MOD .## ':' EMIT .## ':' EMIT .## ;
3725 .TIMER                   \ → 01:02:05
```

**5.** Lower-case letters are 32 more than capitals:

```forth
: .CAPS ( c-addr u -- ) BOUNDS ?DO I C@ DUP 'a' 'z' 1+ WITHIN IF 32 - THEN EMIT LOOP ;
S" Hello, World" .CAPS        \ → HELLO, WORLD
```

### Chapter 9

**1.** Store the four tokens in a table and pick one with the number:

```forth
CREATE OPS ' + , ' - , ' * , ' / ,
: CALC ( a b n -- result ) CELLS OPS + @ EXECUTE ;
7 3 2 CALC .          \ → 21
```

**2.** Like `ARRAY`, but without `CELLS`:

```forth
: BYTES ( n "name" -- ) CREATE ALLOT DOES> ( i -- addr ) + ;
16 BYTES LEDS
1 5 LEDS C!  5 LEDS C@ .   \ → 1
```

**3.** Like `EACH`, but leaving as soon as the word says yes:

```forth
: ANY? ( addr n xt -- flag )
   -ROT CELLS BOUNDS ?DO I @ OVER EXECUTE IF DROP TRUE UNLOOP EXIT THEN CELL +LOOP DROP FALSE ;
: EVEN? ( n -- flag ) 2 MOD 0= ;
CREATE NUMS 3 , 1 , 4 , 1 , 5 ,
NUMS 5 ' EVEN? ANY? . \ → -1
```

**4.** `:NONAME` saves naming two words that are only used once:

```forth
DEFER SHOUT
:NONAME ( -- ) ." HEY" ; IS SHOUT
SHOUT                 \ → HEY
:NONAME ( -- ) ." hey" ; IS SHOUT
SHOUT                 \ → hey
```

**5.** `ENDIF` has to be immediate, and compile what `THEN` would:

```forth
: ENDIF POSTPONE THEN ; IMMEDIATE
: NEG? ( n -- ) 0< IF ." negative" ENDIF ;
-1 NEG?               \ → negative
```

### Chapter 10

**1.** π times the radius squared:

```forth
2.5E0 FSQUARE PI F* F.        \ → 19.6349540849362
```

**2.** Multiply by the metres in a kilometre and divide by the seconds in an hour:

```forth
100E0 1000E0 F* 3600E0 F/ F.  \ → 27.7777777777778
```

**3.** Three float variables hold a, b and c, since locals cannot hold floats (Chapter 11):

```forth
FVARIABLE QA  FVARIABLE QB  FVARIABLE QC
: QUADRATIC ( F: a b c -- x1 x2 )
   QC F! QB F! QA F!
   QB F@ FSQUARE 4E0 QA F@ F* QC F@ F* F- FSQRT   \ F: root
   FDUP QB F@ F- 2E0 QA F@ F* F/                  \ F: root x1
   FSWAP FNEGATE QB F@ F- 2E0 QA F@ F* F/ ;       \ F: x1 x2
1E0 -5E0 6E0 QUADRATIC F. F.  \ → 2. 3.
```

**4.** Subtract the coordinates and let `FHYPOT` do the rest:

```forth
: FDIST ( F: x1 y1 x2 y2 -- d ) FROT F- FROT FROT F- FHYPOT ;
1E0 2E0 4E0 6E0 FDIST F.      \ → 5.
```

**5.** A loop in steps of 15, converting each angle to a float in radians:

```forth
: SINES ( -- ) 91 0 DO CR I 3 .R I S>F DEG>RAD FSIN 8 4 F.R 15 +LOOP ;
SINES
```

```
  0  0.0000
 15  0.2588
 30  0.5000
 45  0.7071
 60  0.8660
 75  0.9659
 90  1.0000
```

### Chapter 11

**1.** With names, the order of the fetches and stores is easy to follow:

```forth
: SWAP-VARS {: a1 a2 -- :} a1 @ a2 @ a1 ! a2 ! ;
VARIABLE LEFT  VARIABLE RIGHT
1 LEFT !  2 RIGHT !
LEFT RIGHT SWAP-VARS  LEFT ? RIGHT ?   \ → 2 1
```

**2.** Test both ends, then leave n:

```forth
: RANGE-CHECK {: n lo hi -- n :} n lo < n hi > OR ABORT" out of range" n ;
5 1 10 RANGE-CHECK .          \ → 5
50 1 10 RANGE-CHECK .         \ → out of range
```

**3.** `PERCENT` throws; `.PERCENT` catches. `0 .R` prints a number without the space that `.` adds:

```forth
: PERCENT ( part whole -- n ) DUP 0= IF 1 THROW THEN 100 SWAP */ ;
: .PERCENT ( part whole -- )
   ['] PERCENT CATCH IF 2DROP ." no total" ELSE 0 .R ." %" THEN ;
3 4 .PERCENT                  \ → 75%
3 0 .PERCENT                  \ → no total
```

**4.** Nothing at all. So `CATCH` followed later by `THROW` passes an error on if there was one and carries on quietly if there was not, without an `IF`. `.OCTAL` in the chapter relies on this.

**5.** The same pattern as `.OCTAL`. Anything the word needs goes on the stack under xt:

```forth
: WITH-BASE ( xt base -- ) BASE @ >R BASE ! CATCH R> BASE ! THROW ;
255 ' . 2 WITH-BASE           \ → 11111111
BASE @ .                      \ → 10
```

### Chapter 12

**1.** Walk the list as `.ITEMS` does, adding one for each item:

```forth
\ Needs the list words from the chapter
: ITEM-COUNT ( -- n ) 0 ITEMS BEGIN ?DUP WHILE SWAP 1+ SWAP N.NEXT @ REPEAT ;
1 ADD-ITEM 2 ADD-ITEM 3 ADD-ITEM
ITEM-COUNT .          \ → 3
```

**2.** The same walk, adding values instead of ones:

```forth
\ Needs the list words from the chapter
: SUM-ITEMS ( -- n ) 0 ITEMS BEGIN ?DUP WHILE DUP N.VALUE @ ROT + SWAP N.NEXT @ REPEAT ;
SUM-ITEMS .           \ → 6
```

**3.** Three cells in a row:

```forth
\ Needs the Game of Life words from the chapter
: BLINKER ( -- ) OLD GRID-SIZE ERASE  1 1 LIFE!  2 1 LIFE!  3 1 LIFE! ;
BLINKER SHOW CR
1 GENERATIONS SHOW CR
1 GENERATIONS SHOW
```

```
................
.###............
................
................
................
................

..#.............
..#.............
..#.............
................
................
................

................
.###............
................
................
................
................
```

**4.** Use `ALSO` and `PREVIOUS` around the word:

```forth
VOCABULARY TOOLS
ALSO TOOLS DEFINITIONS
: HELLO-TOOL ( -- ) ." tool" ;
PREVIOUS DEFINITIONS
ALSO TOOLS HELLO-TOOL PREVIOUS   \ → tool
ORDER                 \ → FORTH   ( compiling into FORTH )
```

**5.** `[UNDEFINED]` is the opposite of `[DEFINED]`. CalcForth already has `SQUARE`, so on the PicoCalc this line does nothing:

```forth
[UNDEFINED] SQUARE [IF] : SQUARE ( n -- n*n ) DUP * ; [THEN]
```

### Chapter 13

**1.** Start the file with a comment and the `MARKER` line from the chapter, using a name of your own, such as `-EXERCISES`. Then `INCLUDE` it, or open it with `EDIT` and press F5.

**2.** Count the lines that `READ-LINE` finds; `NIP` drops the length, which is not needed:

```forth
\ Needs LINE-BUF and scores.txt from the chapter
: LINE-COUNT ( c-addr u -- n )
   R/O OPEN-FILE THROW >R  0
   BEGIN LINE-BUF 80 R@ READ-LINE THROW NIP WHILE 1+ REPEAT
   R> CLOSE-FILE THROW ;
S" scores.txt" LINE-COUNT .   \ → 2
```

**3.** Open the file if it exists and create it if not, then move to the end before writing:

```forth
: LOG ( c-addr u -- )
   S" log.txt" FILE-EXISTS? IF
      S" log.txt" W/O OPEN-FILE THROW
   ELSE
      S" log.txt" W/O CREATE-FILE THROW
   THEN >R
   R@ FILE-SIZE THROW R@ REPOSITION-FILE THROW
   R@ WRITE-LINE THROW  R> CLOSE-FILE THROW ;
S" first" LOG  S" second" LOG
CAT log.txt
```

```
first
second
```

**4.** The file id cannot wait on the return stack here, because the `DO` loop keeps its own numbers there. A local holds it instead:

```forth
\ Needs LINE-BUF and scores.txt from the chapter
: HEAD {: c-addr u n | fid -- :}
   c-addr u R/O OPEN-FILE THROW TO fid
   n 0 ?DO
      LINE-BUF 80 fid READ-LINE THROW 0= IF DROP LEAVE THEN
      CR LINE-BUF SWAP TYPE
   LOOP
   fid CLOSE-FILE THROW ;
S" scores.txt" 1 HEAD         \ → Ada 120
```

**5.** Add a line with `.FREE` to `autoexec.fs`.

**6.** Shift the date down to the bottom, then take the year, the month and the day out of it with `RSHIFT` and `AND`. Pictured numeric output gives the month and day their leading zeros:

```forth
: 2DIGITS ( n -- ) 0 <# # # #> TYPE ;
: .FAT-DATE ( time -- )
   16 RSHIFT  DUP 9 RSHIFT 1980 + 0 .R  [CHAR] - EMIT
   DUP 5 RSHIFT 15 AND 2DIGITS  [CHAR] - EMIT  31 AND 2DIGITS ;
$5D8A 16 LSHIFT .FAT-DATE      \ → 2026-12-10
```

`$5D8A` is 46 × 512 + 12 × 32 + 10: the year 1980 + 46, the 12th month, the 10th day.

**7.** Read the names as `DU` does, and print those that end in `.fs`. A name shorter than three characters cannot:

```forth
\ Needs NAME-BUF, NEW-FILE and demo from the chapter
: FS? ( c-addr u -- flag )   \ does a name end in .fs?
   DUP 3 < IF 2DROP FALSE EXIT THEN  + 3 - 3 S" .fs" COMPARE 0= ;
: FS-FILES ( c-addr u -- )
   DIR-OPEN THROW >R
   BEGIN NAME-BUF 64 R@ DIR-READ THROW WHILE
      NAME-BUF SWAP 2DUP FS? IF CR TYPE ELSE 2DROP THEN
   REPEAT DROP
   R> DIR-CLOSE THROW ;
S" demo/three.fs" NEW-FILE
S" demo" FS-FILES             \ → three.fs
```

### Chapter 14

**1.** Half the spare columns go on the left:

```forth
: AT-CENTRE ( c-addr u -- ) COLS OVER - 2/ ROWS 2/ AT-XY TYPE ;
PAGE S" Ada Lovelace" AT-CENTRE
```

**2.** Set the ink, then print the number:

```forth
: .COLOURS ( -- ) 16 0 DO I INK I . LOOP 15 INK ;
.COLOURS
```

**3.** Leave the last row free, so that drawing the bottom edge does not scroll the screen. The title overwrites part of the top edge:

```forth
\ Needs BOX from the chapter
PAGE 0 0 COLS ROWS 1- BOX
2 0 AT-XY ."  My PicoCalc "
```

**4.** Remember where the bar starts, and draw it again in the same place each time:

```forth
\ Needs BAR from the chapter
: PROGRESS ( -- )
   AT-XY?  101 0 DO  2DUP AT-XY  I 30 BAR  I 4 .R ." %"  50 MS  LOOP  2DROP ;
PROGRESS
```

**5.** Change the palette, then use the entry like any other:

```forth
255 128 0 RGB 8 PALETTE!
8 INK ." Warning: battery low" 15 INK
```

### Chapter 15

**1.** Draw the biggest circle first and the smaller ones on top:

```forth
: TARGET ( -- )
   5 0 DO  I 2 MOD IF WHITE ELSE RED THEN COLOR  160 160 100 I 20 * - FILL-CIRCLE  LOOP ;
PAGE CURSOR-OFF TARGET
```

**2.** One loop draws both sets of lines. The step stays on the stack, and `DUP +LOOP` uses a copy of it each time:

```forth
: GRID-LINES ( step -- )
   GRAY COLOR  320 0 DO  I 0 I 319 LINE  0 I 319 I LINE  DUP +LOOP  DROP ;
PAGE CURSOR-OFF 20 GRID-LINES
```

**3.** A random colour is any 16-bit number:

```forth
: SCATTER ( -- ) 1000 0 DO 320 RND 320 RND 65536 RND PIXEL LOOP ;
PAGE CURSOR-OFF SCATTER
```

**4.** Five lines with turns of 144° bring the turtle back to where it started. Storing straight into `TX` and `TY` moves it without drawing, and `90 RIGHT` points it to the right, so that the star fits on the screen:

```forth
\ Needs the turtle words from the chapter
: STAR ( length -- ) 5 0 DO DUP FORWARD 144 RIGHT LOOP DROP ;
PAGE CURSOR-OFF HOME  50E0 TX F!  139E0 TY F!  90 RIGHT  YELLOW COLOR 220 STAR
```

**5.** Compare the speeds before and after moving: if either has changed sign, the ball has bounced:

```forth
\ Runs until you press a key, and needs AXIS and the variables from the chapter
: BOUNCE-TRAIL ( -- )
   PAGE CURSOR-OFF  160 BX !  100 BY !  3 DX !  2 DY !  YELLOW COLOR
   BEGIN
      DX @ DY @
      BX DX 8 311 AXIS  BY DY 16 311 AXIS
      DY @ <> SWAP DX @ <> OR IF 65536 RND COLOR THEN
      BX @ BY @ 8 FILL-CIRCLE  20 MS
   KEY? UNTIL
   KEY DROP  CURSOR-ON PAGE ;
BOUNCE-TRAIL
```

**6.** `IMAGE-DRAW` returns 0 when it has drawn the picture, so `?DUP` keeps only an error code:

```forth
\ Needs a picture on the SD card
: SHOW ( c-addr u -- ) PAGE CURSOR-OFF 0 0 320 320 IMAGE-DRAW ?DUP IF ." error " . THEN ;
S" /pictures/garden.jpg" SHOW
```

**7.** `DIR-INFO` is true for a folder, which is passed over; each file's name goes on the end of the folder's to make its path:

```forth
\ Needs SHOW and pictures in /pictures
CREATE PIC-NAME 64 ALLOT
CREATE PIC-PATH 80 ALLOT
: SLIDES ( -- )
   S" /pictures" DIR-OPEN THROW >R
   BEGIN PIC-NAME 64 R@ DIR-READ THROW WHILE
      R@ DIR-INFO NIP NIP NIP 0= IF
         S" /pictures/" PIC-PATH PLACE  PIC-NAME SWAP PIC-PATH +PLACE
         PIC-PATH COUNT SHOW  2000 MS
      ELSE DROP THEN
   REPEAT DROP
   R> DIR-CLOSE THROW  CURSOR-ON PAGE ;
SLIDES
```

### Chapter 16

**1.** Keep reading keys until one is between `1` and `3`, then turn the character into a number:

```forth
\ Waits for a key
: MENU ( -- n )
   CR ." 1 New game" CR ." 2 High scores" CR ." 3 Quit" CR
   BEGIN KEY DUP '1' '4' WITHIN 0= WHILE DROP REPEAT  '0' - ;
MENU .
```

**2.** Split one try into a word of its own, and keep the smallest time. A press that comes too soon counts as 9999 ms:

```forth
\ Waits for keys
: ONE-TRY ( -- ms )
   CR ." Get ready..."  2000 RND 1000 + MS
   KEY? IF KEY DROP 9999 EXIT THEN
   CR ." Now!"  TICKS  KEY DROP  TICKS SWAP - ;
: REACTION5 ( -- )
   9999  5 0 DO ONE-TRY DUP CR . ." ms" MIN LOOP
   CR ." Best: " . ." ms" ;
REACTION5
```

**3.** Keep the best score in a variable, which lasts until the PicoCalc is switched off:

```forth
\ Needs the Catch game
VARIABLE HIGH
: PLAY-CATCH ( -- ) CATCH-GAME  SCORE @ HIGH @ MAX HIGH !
   CR ." Score " SCORE ? ." High score " HIGH ? ;
```

**4.** Make the width a value instead of a constant, by changing its line in `catch.fs` to `48 VALUE PADDLE-W`. Add `48 TO PADDLE-W` to `START`, and change `LANDED` so that every fifth catch rubs the paddle out and makes it smaller:

```forth
\ Needs the Catch game, with PADDLE-W as a value
: LANDED ( -- )
   CAUGHT? IF
      1 SCORE +!  SPEED @ 1+ 8 MIN SPEED !
      SCORE @ 5 MOD 0= IF BLACK BAT  PADDLE-W 4 - 16 MAX TO PADDLE-W THEN
   ELSE 1 MISSES +! THEN
   .STATUS NEW-ROCK ;
```

`LANDED` has to be changed in the file, before `FALL`, because a new definition at the end would not be used by the `FALL` already compiled (Chapter 4).

**5.** `CASE` sorts the keys; the flag left for `UNTIL` says whether to stop:

```forth
\ Waits for keys until you press Esc
: DIE ( -- n ) 6 RND 1+ ;
: DICE ( -- )
   BEGIN
      KEY CASE
         K-ENTER OF CR DIE DIE 2DUP . . ." = " + . FALSE ENDOF
         K-ESC OF TRUE ENDOF
         FALSE SWAP
      ENDCASE
   UNTIL ;
DICE
```

### Chapter 17

**1.** Use the `MAJOR` table from the chapter, read backwards:

```forth
\ Needs NOTE>HZ and MAJOR from the chapter
: DOWN-SCALE ( n -- ) 0 7 DO DUP MAJOR I + C@ + NOTE>HZ 250 TONE -1 +LOOP DROP ;
48 DOWN-SCALE
```

**2.** Thirteen notes, because the octave note at the top is the thirteenth:

```forth
\ Needs NOTE>HZ from the chapter
: CHROMATIC ( n -- ) 13 0 DO DUP I + NOTE>HZ 150 TONE LOOP DROP ;
48 CHROMATIC
```

**3.** Pick a step of the scale and a length at random:

```forth
\ Needs NOTE>HZ and MAJOR from the chapter
: RANDOM-TUNE ( -- ) 16 0 DO 48 MAJOR 8 RND + C@ + NOTE>HZ 4 RND 1+ 100 * TONE LOOP ;
RANDOM-TUNE
```

**4.** Happy Birthday, in F major and three-four time:

```forth
S" T100 O4 C8.C16 D4 C4 F4 E2 C8.C16 D4 C4 G4 F2 C8.C16 >C4 <A4 F4 E4 D4 B-8.B-16 A4 F4 G4 F2" PLAY
```

**5.** Define the two sounds near the top of `catch.fs`, before `LANDED`, and change `LANDED` to use them:

```forth
\ Needs the Catch game
: LANDED ( -- )
   CAUGHT? IF CATCH-SOUND 1 SCORE +!  SPEED @ 1+ 8 MIN SPEED !
   ELSE MISS-SOUND 1 MISSES +! THEN
   .STATUS NEW-ROCK ;
```

**6.** A table holds the steps above the note; each note is let go before the next starts:

```forth
CREATE STEPS 0 C, 4 C, 7 C, 12 C,
: ARPEGGIO ( note instrument -- )
   4 0 DO  OVER STEPS I + C@ +  100  2 PICK NOTE-ON  250 MS NOTE-OFF  LOOP 2DROP ;
60 0 ARPEGGIO  67 6 ARPEGGIO
```

**7.** Looking at the keyboard twenty times a second keeps the wait short, and the time is printed once every twenty looks:

```forth
\ Needs an MP3 or WAV file playing
: WAIT-STREAM ( -- )
   BEGIN STREAM-PLAYING? WHILE
      STREAM-TIME DROP 1000 / .
      20 0 DO KEY? IF KEY DROP STREAM-STOP UNLOOP EXIT THEN 50 MS LOOP
   REPEAT ;
S" /music/song.wav" WAV-PLAY THROW WAIT-STREAM
```

### Chapter 18

**1.** `WITHIN` also rules out −1, the value for an unknown level:

```forth
: LOW-BATTERY? ( -- flag ) BATTERY 0 15 WITHIN  CHARGING? 0= AND ;
```

**2.** Remember the brightness and the time of the last key; Esc stops the saver:

```forth
\ Waits for keys until you press Esc
VARIABLE LAST-KEY  VARIABLE BRIGHT
: SAVER ( -- )
   BACKLIGHT@ BRIGHT !  TICKS LAST-KEY !
   BEGIN
      KEY? IF
         KEY K-ESC = IF BRIGHT @ BACKLIGHT EXIT THEN
         TICKS LAST-KEY !  BRIGHT @ BACKLIGHT
      THEN
      TICKS LAST-KEY @ - 30000 > IF 10 BACKLIGHT THEN
      50 MS
   AGAIN ;
SAVER
```

**3.** `TICKS` counts milliseconds since start-up:

```forth
: .UPTIME ( -- ) TICKS 1000 / 60 /MOD 60 /MOD . ." h " . ." min " . ." s" ;
.UPTIME
```

**4.** A byte at a time, with `PSRAMC!`:

```forth
: FILL-MILLION ( -- ) 1000000 0 DO I 255 AND I PSRAMC! LOOP ;
FILL-MILLION
123456 PSRAMC@ .      \ → 64
```

**5.** `TIME-IT` runs `FIB` with the number under it, and `DROP` throws the answer away. The second takes about 11 times as long, because each step up in n multiplies the number of calls by about 1.6, and 1.6 to the power 5 is about 11:

```forth
: FIB ( n -- f ) DUP 2 < IF EXIT THEN DUP 1- RECURSE SWAP 2 - RECURSE + ;
20 ' FIB TIME-IT DROP
25 ' FIB TIME-IT DROP
```

**6.** Font 2 is the largest. `DEFAULT` puts each setting back to its standard value, which is how they were unless they had been changed before:

```forth
\ Needs a PicoCalc
OPTION FONT 2
OPTION INK BRIGHT-YELLOW
OPTION PAPER BLUE
\ ... switch off and on, then:
OPTION FONT DEFAULT
OPTION INK DEFAULT
OPTION PAPER DEFAULT
```

**7.** The port is opened once, outside the word. `WRITE-LINE` sends the line with an end of line, `READ-LINE` reads it back without one, and `COMPARE` gives 0 when the two are the same:

```forth
\ Needs GP4 joined to GP5
115200 4 5 UART-OPEN THROW VALUE WIRE
: ECHO-TEST ( c-addr u -- flag )
   2DUP WIRE WRITE-LINE THROW  WIRE FLUSH-FILE THROW
   PAD 80 WIRE READ-LINE THROW DROP  PAD SWAP COMPARE 0= ;
S" Testing, testing" ECHO-TEST .   \ → -1
```

### Chapter 19

**1.** Leave at once if already connected:

```forth
: ONLINE ( -- ) WIFI? IF EXIT THEN  S" MyNetwork" S" my password" WIFI-CONNECT THROW ;
ONLINE
```

**2.** A chain of tests, strongest first:

```forth
: .SIGNAL ( -- )
   RSSI DUP -55 > IF DROP ." excellent" EXIT THEN
   DUP -67 > IF DROP ." good" EXIT THEN
   -75 > IF ." fair" ELSE ." weak" THEN ;
.SIGNAL           \ → excellent
```

**3.** `autoexec.fs` is interpreted, not compiled, so the decision needs `[IF]` from Chapter 12:

```forth
10000 WIFI-WAIT [IF] .TIME [ELSE] .( offline) [THEN]
```

**4.** It prints `0 192.168.1.1`. An address written out in full needs no name server, so `RESOLVE` converts it straight away.

**5.** Test the ior; after a failure, the address left under it is not needed:

```forth
: .HOST ( c-addr u -- ) RESOLVE IF DROP ." unknown host" ELSE .IP THEN ;
S" test.lan" .HOST            \ → 10.77.0.1
S" nosuch.lan" .HOST          \ → unknown host
```

### Chapter 20

**1.** Connect, then pass lines back and forth until `ACCEPT` returns an empty line:

```forth
\ Waits for you to type lines, and needs the words from the chapter
CREATE TYPED 80 ALLOT
: CHAT ( -- )
   SERVER 7007 TCP-CONNECT THROW TO CONN
   GET-LINE TYPE CR
   BEGIN TYPED 80 ACCEPT ?DUP WHILE
      TYPED SWAP CONN WRITE-LINE THROW
      CR GET-LINE TYPE CR
   REPEAT
   CONN CLOSE-FILE THROW ;
CHAT
```

**2.** Count the visitors, and send the number with pictured output. `WRITE-FILE` sends text without ending the line. Load this before `VISITS` and `SERVE`, in place of the first `VISIT`, so that they use it:

```forth
\ Needs LISTENER and CLIENT from the chapter
VARIABLE VISITORS
: VISIT ( -- )
   LISTENER TCP-ACCEPT THROW TO CLIENT
   1 VISITORS +!
   S" Hello, visitor number " CLIENT WRITE-FILE THROW
   VISITORS @ 0 <# #S #> CLIENT WRITE-LINE THROW
   CLIENT CLOSE-FILE THROW ;
```

**3.** A failed connection still leaves a file id, which is not needed:

```forth
: PORT-OPEN? ( c-addr u port -- flag )
   TCP-CONNECT IF DROP FALSE ELSE CLOSE-FILE DROP TRUE THEN ;
S" test.lan" 7007 PORT-OPEN? .   \ → -1
S" test.lan" 7999 PORT-OPEN? .   \ → 0
```

**4.** Build the reversed line in a buffer, then send it. Locals keep the loop simple:

```forth
\ Needs LINE, LISTENER and CLIENT from the chapter
CREATE REVERSED 256 ALLOT
: REVERSE-INTO {: a u -- c-addr u :}
   u 0 ?DO  a I + C@  REVERSED u 1- I - + C!  LOOP  REVERSED u ;
: VISIT ( -- )
   LISTENER TCP-ACCEPT THROW TO CLIENT
   LINE 256 CLIENT READ-LINE THROW DROP
   LINE SWAP REVERSE-INTO CLIENT WRITE-LINE THROW
   CLIENT CLOSE-FILE THROW ;
```

**5.** A two-second timeout turns silence into ior −314:

```forth
\ Needs LINE from the chapter
0 VALUE ASKER
: UDP-ASK ( c-addr u -- )
   0 UDP-OPEN THROW TO ASKER
   2000 ASKER SOCKET-TIMEOUT
   S" test.lan" RESOLVE THROW 7008 ASKER UDP-SEND THROW
   LINE 256 ASKER UDP-RECEIVE
   IF DROP DROP DROP ." no answer" ELSE 2DROP LINE SWAP TYPE THEN
   ASKER CLOSE-FILE THROW ;
S" hello" UDP-ASK             \ → udp:olleh
```

### Chapter 21

**1.** Read the answer line by line, as from a file:

```forth
CREATE LINE-BUF 258 ALLOT
: FETCH-LINES ( c-addr u -- n )
   HTTP-GET THROW >R  0
   BEGIN LINE-BUF 256 R@ READ-LINE THROW NIP WHILE 1+ REPEAT
   R> CLOSE-FILE THROW ;
S" http://test.lan:8080/hello.txt" FETCH-LINES .   \ → 2
```

**2.** A failed request leaves a file id that is not needed; a successful one must be closed:

```forth
: ONLINE? ( -- flag )
   S" http://test.lan:8080/hello.txt" HTTP-GET IF DROP FALSE EXIT THEN
   CLOSE-FILE DROP  HTTP-STATUS 200 = ;
ONLINE? .             \ → -1
```

**3.** The element goes in the page's head. Its attributes contain double quotes, so the string needs `S\"`, where `\"` stands for a quote:

```forth
\ Needs the web server from the chapter
: PAGE-BODY ( -- )
   S\" <html><head><meta http-equiv=\"refresh\" content=\"5\"></head>" SEND
   S" <body><h1>Hello from the PicoCalc</h1>" SEND
   S" <p>Battery: " SEND  BATTERY N>S SEND  S" %</p>" SEND
   S" <p>Running for " SEND  TICKS 1000 / N>S SEND  S"  seconds</p>" SEND
   S" </body></html>" SEND ;
```

As with the Catch game, the new `PAGE-BODY` has to replace the old one in the file, before `RESPOND`, so that `RESPOND` uses it.

**4.** Send each part with two digits, hours first:

```forth
\ Needs the web server from the chapter
: SEND-2 ( n -- ) 0 <# # # #> SEND ;
: SEND-TIME ( -- ) TIME&DATE 2DROP DROP  SEND-2 S" :" SEND SEND-2 S" :" SEND SEND-2 ;
```

Then add `S" <p>Time: " SEND SEND-TIME S" </p>" SEND` to `PAGE-BODY`.

**5.** Build the body in a counted string, then post it:

```forth
CREATE FORM 32 ALLOT
: POST-SCORE ( n -- )
   S" score=" FORM PLACE  0 <# #S #> FORM +PLACE
   FORM COUNT S" application/x-www-form-urlencoded" S" http://test.lan:8080/scores"
   HTTP-POST THROW CLOSE-FILE THROW  HTTP-STATUS . ;
42 POST-SCORE         \ → 201
```

### Chapter 22

**1.** It should: the screen editor draws with ANSI escape sequences, which the terminal understands.

**2.** For example, at the end of `autoexec.fs`:

```forth
\ Needs a Pico 2 W
S" a password of your own" TELNET-PASSWORD
TELNET-ON
```

**3.** Run `python3 -m http.server 8000` in the folder, then `INCLUDE http://` followed by the computer's address, `:8000/` and the file name. After changing the file, press Up on the PicoCalc to bring the `INCLUDE` line back, and Enter. A `MARKER` line at the top of the program (Chapter 13) removes the old version first.

**4.** `WGET` and `INCLUDE` take their names from the line they are typed on, so inside a definition they need a little help. `EVALUATE` (Chapter 9) runs a `WGET` line built as a string, and `INCLUDED` takes its file name from the stack. Use your computer's address in place of `test.lan`. On the test network, `prog.fs` was a copy of `shout.fs`:

```forth
: GET-PROG ( -- ) S" WGET http://test.lan:8000/prog.fs" EVALUATE  S" prog.fs" INCLUDED ;
GET-PROG
SHOUT             \ → HELLO FROM THE COMPUTER!
```

## Appendix C. Where next

You have now met every part of CalcForth, and you know enough Forth to write programs of your own. This appendix suggests where to go from here: programs to read, books to read, people to talk to and things to build.

### Read the examples

The CalcForth download has an `examples` folder. Copy its files to `/forth` on the SD card and load one with `INCLUDE`:

```forth
\ Needs the example files in /forth on the SD card
INCLUDE snake.fs
SNAKE
```

Reading other people's programs is one of the quickest ways to learn a language, and these are short enough to read in one sitting. Each one uses words from the chapters listed beside it. The last three need a Pico 2 W.

| File | What it does | To start it | Chapters |
|---|---|---|---|
| `mandel.fs` | draws the Mandelbrot set with fixed-point arithmetic | runs as it loads; `MANDEL` runs it again | 3, 15 |
| `turtle.fs` | turtle graphics: a tree and a Koch snowflake | `TREE-DEMO`, `SNOW-DEMO` | 10, 15 |
| `snake.fs` | the snake game, steered with the arrow keys | `SNAKE` | 7, 15, 16 |
| `clock.fs` | a clock face with hands | `CLOCK` | 10, 15, 18 |
| `music.fs` | tunes and sound effects | `ODE`, `ELISE`, `LASER` and others | 17 |
| `files.fs` | writes a file, and counts the words in one | `MAKE-NOTES`, then `WC notes.txt` | 13 |
| `bench.fs` | a few classic benchmarks | `BENCH` | 18 |
| `autoexec.fs` | a start-up file, with most lines commented out | copy it, then edit it | 13, 14 |
| `weather.fs` | the current weather from Open-Meteo | `WEATHER` | 21 |
| `webserver.fs` | a web server with a form that writes on the screen | `SERVE` | 21 |
| `term.fs` | a terminal for telnet servers | `S" host" 23 TERM` | 20 |

### Read the apps

The download also has an `apps` folder: bigger programs, with a menu to start them from, and a library of words to build programs of your own on. Copy the whole folder into `/forth` on the SD card, so that the card has `/forth/apps/menu.fs`, and start the menu:

```forth
\ Needs the apps folder in /forth on the SD card
INCLUDE apps/menu.fs
MENU
```

Its home screen has a tile for each kind of program: SatTrack for amateur satellites; radio programs such as a logbook and a DX cluster; calculators and tools; programs for the Internet on a Pico 2 W, with a terminal for other computers over telnet and SSH; a text editor, a spreadsheet, a calendar and a to-do list; Files, for the folders and files on the card; a world clock, an atlas and a star chart; games, from Snake to chess; Media, with a music player for MOD, MIDI, MP3 and WAV files, a piano, a picture viewer, a drawing program, a video player and a reader for EPUB books; and Settings, for the options of Chapter 18. P makes the PicoCalc start with the menu. Each program is loaded from the card when you choose it and forgotten when it ends, using `MARKER` (Chapter 4), which is how they all fit, even on a Pico.

The programs are a good next step after the examples. They are longer, but they are built in the way this book describes, from small words with stack comments, and the first lines of each file say what it is for and how to run it on its own. The library, in `apps/lib`, has words for screens and menus, dates and time zones, the Sun and the Moon, maps, JSON and the web, among others; its README describes them, with a first program to try.

### Keep the manual at hand

The CalcForth manual, `MANUAL.md` in the `docs` folder of the download, lists every word that CalcForth adds to the standard, with its stack effect, and explains how the system works: memory, error codes, the editor's keys and the networking words in full. On the PicoCalc itself, `HELP` lists the most useful words, `APROPOS` finds words by name, and `SEE` shows how a word was defined (Chapter 4).

### Books

All of these can be read free of charge.

**Starting Forth**, by Leo Brodie, is the classic introduction, as entertaining as it is clear. FORTH, Inc. publishes it at [forth.com/starting-forth](https://www.forth.com/starting-forth/), both as a scan of the 1981 first edition and as an online edition updated for modern standard systems. The online edition assumes 32-bit cells and division that rounds towards zero, as CalcForth has. Its Chapter 3 describes a block editor; CalcForth has blocks (Chapter 13) but not that editor, so use files and `EDIT` instead.

**Thinking Forth**, also by Leo Brodie, is about designing programs rather than about the words: how to split a problem into words, how to name them, and when to stop. It was written in 1984, before today's standard, so a few of its words have changed (see the next section). The Thinking Forth project publishes it under a Creative Commons licence at [thinking-forth.sourceforge.net](https://thinking-forth.sourceforge.net/).

**Programming Forth**, by Stephen Pelc of MicroProcessor Engineering, is a thorough modern introduction for readers who already program in other languages. MPE offers its 2011 revision as a free PDF from [mpeforth.com](https://www.mpeforth.com/).

**The Forth-2012 standard**, at [forth-standard.org](https://forth-standard.org/), is the last word on what each standard word does. Each word has its definition and the reasons behind it, and many have tests that show them at work.

### Older Forth

Books and programs from before the 1994 standard sometimes use words that have since changed or gone. Most have a direct replacement:

| Older word | Use instead |
|---|---|
| `<BUILDS` … `DOES>` | `CREATE` … `DOES>` |
| `ENDIF` | `THEN` |
| `MINUS` | `NEGATE` |
| `NOT` | `0=` for a flag, `INVERT` for bits |
| `?TERMINAL` | `KEY?` |
| `R` | `R@` |
| `EXPECT` | `ACCEPT` |
| `COMPILE`, `[COMPILE]` | `POSTPONE` |
| `' name` inside a definition | `['] name` |
| `5 VARIABLE X` | `VARIABLE X  5 X !` |

Three things changed without changing their names. A true flag was 1 in Forth-79 and has been −1 since Forth-83, so a program that uses a flag as the number 1 needs `NEGATE` after the test. In fig-Forth and Forth-79, `LEAVE` only made the loop end at the next `LOOP`, so the rest of that pass still ran; now it leaves at once. And Forth-83 rounded division down, where CalcForth's `/` rounds towards zero. They differ only when the two numbers have different signs, and `FM/MOD` gives the older answer:

```forth
-7 2 / .              \ → -3
-7 S>D 2 FM/MOD . .   \ → -4 1
```

### Join in

The ClockworkPi forum, at [forum.clockworkpi.com](https://forum.clockworkpi.com/), has a section for the PicoCalc, where owners share programs and help each other. It has threads on Forth, among the other languages people run on the PicoCalc.

### Things to build

Some ideas, with the chapters that help most:

- **A better calculator.** The PicoCalc looks like a calculator, and Forth already thinks in reverse Polish. Show the floating-point stack in a large font, and give the function keys jobs such as square root and memory. (Chapters 10, 14 and 16.)
- **A Morse code trainer.** Send random letters as tones, wait for the answer from the keyboard, and speed up as the score improves. (Chapters 8, 16 and 17.)
- **A text adventure.** Keep the rooms in a table, read their descriptions from files, and split each command into words with the string words. (Chapters 7, 8, 12 and 13.)
- **Breakout or Tetris.** Start from Catch, which already has a paddle and a falling rock, and add a wall of bricks kept in an array. (Chapters 7, 15 and 16.)
- **A logger.** Every minute, add the time, the battery level and the chip's temperature to a file; later, draw the readings as a graph. (Chapters 13, 15 and 18.)
- **A drawing program.** Move a cross-hair with the arrow keys and plot with Enter. Save the picture as a file of commands, which a word can read back and draw again. (Chapters 13, 15 and 16.)
- **PicoCalcs talking.** With two Pico 2 Ws on one network, one can listen while the other connects, and they can chat or play a game against each other. Or let a web server keep a guest book in a file. (Chapters 13, 20 and 21.)
- **Your own toolbox.** Gather the words you find yourself typing again and again into a file, and load it from `autoexec.fs` with `REQUIRE`. (Chapter 13.)

Whatever you build, build it the way this book has: a few lines at a time, trying each word at the prompt as soon as it exists. That habit, more than any word in the dictionary, is what makes Forth such a pleasant language to work in.
