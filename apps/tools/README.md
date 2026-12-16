# Tools

Calculators and tools for math, electronics and amateur radio. Open them
from the Tools tile of the [menu](../README.md), or on their own:

```forth
INCLUDE apps/tools/tools.fs
TOOLS
```

![The tools](images/tools.png)

| Tool | Word | What it does |
|---|---|---|
| Forth tutor | `TUTOR` | Forth step by step: lessons in Forth-2012 and CalcForth's own words, with a prompt on each page and tasks it checks |
| Calculator | `CALC` | a scientific RPN calculator with the stack in view: SI prefixes (`4k7`, `100n`), `sin`, `sqrt`, `par` and the rest, and any CalcForth word; Tab changes to formulas as on paper (`2*(3+4)^2`) |
| Programmer's calc | `PROG` | RPN as on the HP-16C: whole numbers of 1 to 64 bits, signed or not, in hex, decimal, octal or binary, with the bits, the character and the IEEE float of X |
| Graphs | `GRAPH` | plots y = f(x), written as on paper (`sin(x)/x`) or as the calculator takes it (`x sin x /`), and finds roots, maxima and minima, slopes and areas |
| Equations | `SOLVE` | every root of a polynomial, complex ones too; the roots of any f(x) = 0 in a range; up to six linear equations, with the determinant |
| Statistics | `STATS` | the mean, median, quartiles and standard deviations of a list; for pairs, a linear, quadratic, exponential, power or logarithmic fit with r and R squared; plots; CSV files |
| Units | `UNITS` | a value in one unit, in all the others of its kind: 14 kinds, from lengths and temperatures to data and fuel economy |
| Dates | `DATES` | the days, weeks, months and weekdays between two dates; a date plus years, months and days; a date's weekday, ISO week, Julian day, Unix time and Easter |
| ASCII table | `ASCII` | each code in four bases, its name, how to type it, and the PicoCalc's characters 128 to 255 |
| Unicode | `UNICODE` | a Unicode character map: browse by block, find characters by name, and see each one's UTF-8, UTF-16 and escapes |
| Ohm's law | `OHM` | any two of volts, amps, ohms and watts give the other two |
| Resistors | `RESISTOR` | the nearest E-series value and its colour bands, a divider from standard values, series and parallel |
| SMD codes | `SMD` | what the code on a surface-mount resistor, capacitor or coil means (3 and 4 digits, R and N, EIA-96, EIA-198), and the codes for a value |
| Reactance | `LC` | LC resonance, reactances, RC and L/R time constants and corner frequencies |
| Coils | `COIL` | turns on toroid cores for an inductance, and air-core coils |
| Filters | `FILTER` | LC low-pass, high-pass and band-pass filters, Butterworth or Chebyshev, up to 9 parts: the parts' values and a plot of the loss |
| 555 timer | `NE555` | an astable's resistors from any two of R1, R2, frequency and duty cycle (with or without a diode), and a monostable's pulse |
| Smith chart | `SMITH` | a load on the chart, its SWR and reflection, and a match built a step at a time from parts and lengths of line |
| Scope | `SCOPE` | a signal on GP28 as a wave, as a spectrum, or as Morse code read out |

The radio tools (antennas, SWR, L networks, power, paths, propagation,
locators and Morse code) are in the [Radio](../radio/README.md) menu.

Many tools are worksheets: Up and Down choose a row, typing a value and
Enter puts it in, Left and Right change a choice, Del clears a value, and
the rest is worked out at once. Values can have SI prefixes (`4k7` or
`4.7k`, `100n`). `?` shows the keys.

## Forth tutor

![The tutor's first lesson, with a line tried at its prompt](images/tutor.png)

The tutor teaches Forth from the first number on the stack to defining
words, the standard's word sets, and then CalcForth's own: the screen,
graphics, sound, files, the hardware and the network. Each lesson is a few
pages; each page has a prompt at the bottom where you try what it shows,
with the stacks in view, and many end with a task the tutor checks, such
as a word to define that must give the right answers. At the prompt, a
line of its own gives Enter for the next page, `<` for the one before, `?`
for a hint, `=` for the page again and `#` for the list of lessons. Your
place and the tasks done are kept in `apps/tools/tutor.sav`. The lessons
are the text file `apps/tools/tutor.txt`, which says at its top how to
write more.

## Calculator

![The calculator in algebraic mode: SI prefixes, sin and cos](images/calc-algebra.png)

The calculator works in RPN: numbers go on the stack and words such as
`+`, `sin` and `par` act on them. **Tab** changes to algebraic entry, where
a line is a formula as on paper, `2*(3+4)^2` or `sin(30)+1`, worked out
when Enter is pressed; `ans` is the last answer, and a line that starts
with an operator (`*2`) carries on from it. **Tab** again goes back to
RPN. The mode shows in the title.

## Graphs

![sin(x)/x from -10 to 10, the cursor near its peak](images/graph.png)

`GRAPH` plots a formula written as on paper (`sin(x)/x`, `x^2 - 2`) or as
the calculator takes it (`x sin x /`). **E** types a new formula, **X** and
**Y** set the ranges (no y range scales it to fit), Left and Right move
the cursor (`,` and `.` a pixel at a time), and Up and Down zoom around
it. **R** finds the root nearest the cursor, **M** the nearest maximum or
minimum, **D** the slope there, and **S** then **I** the area from a mark
to the cursor. **A** changes between degrees and radians, and `?` shows
the keys.

## Equations

`SOLVE` has three kinds of problem; Tab goes from one to the next, and the
answers follow each change.

- **Polynomial**: the coefficients from the highest power down, so
  `1 0 -2` is x² − 2. All its roots, real and complex, by the
  Durand–Kerner method; roots at 0 are taken out first.
- **f(x) = 0**: a formula as the calculator and the plotter take it
  (`x cos x -` is cos x − x), and a range. The range is cut into 400
  steps; each change of sign is halved down to its root (poles, where the
  sign changes through infinity, are passed over), and a low point that
  touches 0 is a root too. Angles are in radians; put `deg` first for
  degrees.
- **Linear equations**: up to six, each as its coefficients and then the
  right-hand side (`2 1 -1 8` is 2x₁ + x₂ − x₃ = 8). Gauss–Jordan
  elimination, with the determinant; it says so when there is no single
  answer.

## Statistics

![Statistics of a made-up CSV file, with a straight line fitted](images/stats.png)

Type a number to add it to the list, or two (`12.5, 3` or `12.5 3`) to add
a pair. The list is kept in `apps/tools/stats.csv`; **I** reads the columns
of any CSV file. **F** chooses the fit for the pairs, **Tab** plots the
pairs with the fit (or, for a list, how its numbers are spread), and **P**
gives the y the fit predicts for an x. The standard deviation is shown
both ways, dividing by n − 1 (a sample) and by n; the quartiles are the
medians of the lower and upper halves.

## Filters

![A 5-part Chebyshev low-pass filter for 40 m](images/filter.png)

`FILTER` designs ladders of coils and capacitors between equal source and
load impedances: low-pass, high-pass or band-pass, Butterworth (flat, 3 dB
down at the cutoff) or Chebyshev (steeper, with ripple in the pass band),
of 1 to 9 parts, starting with a part across the line (pi) or in series
(T). It lists each part's value from the source end, and the loss an
octave beyond the cutoff; an even-order Chebyshev filter needs the load
it shows. In a band-pass filter each part becomes a tuned pair. **P**
plots the loss. Use the nearest standard values: the plot shows the
design, not the parts.

## Scope

![A made-up 1.2 kHz signal as a wave](images/scope.png) ![The same signal as a spectrum](images/scope-spectrum.png) ![Made-up Morse code, read out](images/scope-cw.png)

The scope reads the PicoCalc's free analogue pin, GP28, with the ADC
filling a buffer by DMA, at up to 500,000 samples a second. The pin takes
0 to 3.3 V, so a signal comes in through a capacitor, with the pin held at
1.65 V by two equal resistors from 3.3 V and ground; a radio's audio out
is fine at a moderate volume.

- **W**, the wave: Left and Right change the rate, Up and Down the height,
  and **T** turns the trigger on or off (on, each picture starts where the
  signal rises through its middle); it shows the lowest and highest levels
  and the frequency.
- **S**, the spectrum: 256 points with a Hann window, the strongest
  frequency marked.
- **C**, the CW decoder: it listens for a tone (700 Hz, or the strongest
  in the spectrum when C is pressed there; Up and Down move it), follows
  the sender's speed, and writes what it hears, with the speed in words a
  minute.

Space holds the picture in each, and Esc leaves.

## Smith chart

![A match on the Smith chart (made-up values)](images/smith.png)

**Z** types the load (`25-j30` or `25 -30`), and the chart shows it with
its SWR circle, return loss, reflection and admittance. **S** adds a part in
series and **P** one across the line (`120nH`, `56pF`, or a reactance such
as `j25`), and **T** a length of line in electrical degrees; each step is
drawn from where the last one ended, and the aim is the centre. **U**
takes the last step back, **F** sets the frequency and **0** the
impedance of the line and chart.
