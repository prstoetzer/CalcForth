# Internet

Programs that fetch from the Internet: the weather, news, stock prices,
Wikipedia, a web browser for text, a Gopher client, and a terminal for
other computers and devices (telnet, SSH, serial ports and Bluetooth); the menu also
has the earthquakes from the World programs, and the space weather and
spotting programs from the [Radio](../radio/README.md) programs. They need a Pico 2 W on Wi-Fi: set
it up once with `WIFI-SETUP` at the prompt, and CalcForth joins the network
at each start. Without Wi-Fi they show what they fetched last, from the SD
card. Open them from the Internet tile of the [menu](../README.md), or on
their own:

```forth
INCLUDE apps/net/net.fs
NET
```

## Weather

| | | |
|---|---|---|
| ![Now](images/weather.png) | ![By the hour](images/weather-hours.png) | ![By the day](images/weather-days.png) |

`WEATHER` shows the weather now, hour by hour for two days, and day by day
for a week, from [Open-Meteo](https://open-meteo.com) (free, no key; the
data is under CC BY 4.0). Keys: **1** now, **2** hours, **3** days (Left
and Right go between them; Up and Down move in the lists), **L** a place,
**U** units (°C or °F, km/h or mph, mm or inches), **R** fetch again. A
place is a town's name (from Open-Meteo's list of places), a Maidenhead
locator, or a latitude and longitude; Enter alone takes the grid square
in the Radio menu's My station (or else SatTrack's location). The forecast is fetched again when it is more than half an hour
old, and kept in `apps/net/weather.json`.

## News

![News feeds](images/news.png)

`NEWS` reads headlines and stories from RSS and Atom feeds. Ten are listed
to start with (BBC News, BBC World, NPR, Al Jazeera, The Guardian, Ars
Technica, Hacker News, NASA, the ARRL and AMSAT); **A** adds one by its
address and **D** takes one away. The list is `apps/net/feeds.txt`, a line
each: a name, a bar and the address. Enter opens a feed, then a story;
**R** fetches the feed again. The stories last read are kept in
`apps/net/news.dat`. A story is the summary the feed gives (often all of
it), with the link to the rest, which the web browser can open.

## Stocks

| | |
|---|---|
| ![The watch list](images/stocks.png) | ![A chart](images/stocks-chart.png) |

`STOCKS` keeps a watch list of stocks, indexes, currencies and futures
(`AAPL`, `^GSPC`, `EURUSD=X`, `GC=F`), with each one's price, change and a
line of the day; Enter shows a chart over a day, five days, a month, six
months, a year, five years or all of it (keys 1 to 7), and Left and Right
move along it. **A** adds a symbol, **D** takes one away; the list is
`apps/net/stocks.txt`. (The pictures show sample data.)

The prices come from Yahoo Finance's chart service, which needs no key but
is not an official service: it can refuse for a while (HTTP 429). With a
free key from [Stooq](https://stooq.com), put `STOOQ-KEY yourkey` in
`apps/net/stocks.cfg` to use Stooq instead, with its symbols (`aapl.us`,
`^spx`). Prices can be delayed, and are not for trading.

## Wikipedia

![Wikipedia](images/wiki.png)

`WIKI` finds an article by its title, takes one at random, or opens the last
one again. Articles come as plain text and go to the SD card
(`apps/net/wiki.txt`) as they arrive, so long ones fit, and the last one can
be read without Wi-Fi. Reading: the arrows and PgUp/PgDn move, **S** lists
the sections and **[** **]** go from one to the next, **F** finds words and
**N** the next place. `LANGUAGE de` in `apps/net/wiki.cfg` reads another
language's Wikipedia. Text from Wikipedia is under CC BY-SA 4.0, and each
article ends with where it came from.

## Web browser

![The web browser](images/browser.png)

`BROWSER` shows web pages as text, in the manner of Lynx and ELinks: their
headings, paragraphs and lists, with the links numbered. **Tab** and **`**
choose the next and the last link; Enter follows it, or type a link's
number and Enter; Backspace goes back. **G** goes to an address, **W**
searches the web (with [Marginalia](https://marginalia-search.com), or
another engine set with `SEARCH-WITH address` in `apps/net/browser.cfg`),
**A** adds a bookmark, **I** shows the address, **R** loads the page again,
and **H** goes to the bookmarks. Forms work: choose a field, Enter types
into it, and its button sends it.

It shows no pictures (their descriptions stand in for them) and runs no
JavaScript, so pages made by scripts show little; sites with a text
version (`text.npr.org`, `lite.cnn.com`) work best. A page goes to the SD
card as it comes (`apps/net/page.txt`), so long ones fit, and up to 500
links are numbered.

## Gopher

![A Gopher menu (a made-up one)](images/gopher.png)

`GOPHER` reads gopherspace, the Internet's menus of text from before the
web, which enthusiasts still keep up. Each line of a menu is marked with
what it leads to: **dir** another menu, **txt** a text to read, **ask** a
search, **web** a web address, **bin** a file to save (Y saves it in
`apps/net`). Enter follows a line, Backspace or Left goes back, **G** goes
to an address (`gopher://host:port/1selector`, where the 1 is the type: 1
a menu, 0 a text), **H** goes home (gopher.floodgap.com), **A** adds a
bookmark to `apps/net/gopher.bm` and **B** lists them.

## Terminal

| | |
|---|---|
| ![The connections (made-up ones)](images/terminal.png) | ![A connection](images/terminal-form.png) |

`TERMINAL` uses another computer or device from the PicoCalc, over telnet,
SSH or a plain TCP connection, a serial port on the PicoCalc's pins, or
Bluetooth: a Unix shell, a bulletin board, a router's or a radio's console,
a microcontroller board. It needs CalcForth 1.2.6 or later.
It shows the other computer's screen as a VT100 (with the xterm additions
that programs such as `vi`, `top` and `mc` expect), a VT52, or a dumb
terminal that just prints, using the console's terminal emulation (`TERMINAL-MODE`
in the [manual](../../docs/MANUAL.md#terminal-emulation)): colours, line
drawing and UTF-8 in the characters the fonts have.

The first screen lists the connections kept: Enter connects, **N** makes a
new one, **E** edits one, **D** deletes one, Esc leaves. A connection has a
name, the computer's name or address, the port (23 for telnet, 22 for
SSH), the protocol, the emulation, the size of the letters (small: 64
columns and 40 rows; standard: 53 x 26; large: 40 x 20) and, for SSH, the
user to log in as. For a serial port the computer is the **pins** and the
port its speed in **baud**; for Bluetooth it is the **device**'s address
(and the port is not needed). In the form, Up and Down choose a field, Enter types
into it, Left and Right change a choice, F3 looks for Bluetooth devices
nearby (on a Bluetooth connection), and F2 keeps the connection. They
are kept in `apps/net/terminal.cfg`, a line each:
`name|computer|port|protocol|emulation|letters|user`, the protocol being
`telnet`, `ssh`, `raw`, `serial`, `spp` or `ble`.

In a session every key goes to the other computer, Esc and Ctrl-C
included: the arrows, Home, End, Ins, Del, PgUp, PgDn and the function
keys as xterm sends them (with Ctrl, Shift and Alt), or as a VT52's keys;
a dumb terminal sends only characters. **Brk** (Shift+Esc) is the terminal's own:
it offers **C** to carry on, **D** to disconnect and **L** to change the
size of the letters, which tells the other computer the new number of
rows and columns.

- **Telnet** agrees the terminal's type (`XTERM`, `VT52` or `DUMB`) and
  its size with the other computer, and echoes what is typed itself if
  the other computer will not.
- **Raw** connections send what is typed as it is, with CR LF at the end of
  a line.
- **SSH** (the firmware's [SSH client](../../docs/MANUAL.md#ssh)) logs in
  with a password, typed when asked (it is not kept); three tries. The
  first time it meets a computer it shows the computer's key, its type and
  fingerprint, and asks whether to trust it: compare it with what the
  computer's owner gives (`ssh-keygen -lf` on the computer itself). A
  trusted key is kept in `apps/net/known_hosts`, a line for each computer
  (`host` or `[host]:port`, then the key), and checked each time after.
  If a computer's key has changed, the terminal says so and does not
  connect: if you know why it changed, delete its line from that file.

- **Serial** opens a UART on the pins given (`UART-OPEN` in the
  [manual](../../docs/MANUAL.md#uarts)): two pins, TX then RX, such as
  `4 5` (GP4 and GP5 on the side header, UART1) or `0 1` (UART0, taken
  from the console meanwhile), or a single pin, such as `28`, for a
  one-wire port like an Icom radio's CI-V. Any free pins work: the
  firmware makes a UART with PIO where the chip has none. Enter sends CR.
  A serial port has no end of its own: Brk then **D** disconnects. The
  PicoCalc's pins are 3.3 V: a level shifter is needed for RS-232 or 5 V.
- **SPP** connects to a Bluetooth Classic serial port (a computer, a
  phone app, an HC-05 module), and **BLE** to a Low Energy one: the Nordic
  UART service, or an HM-10's FFE1 characteristic. Press F3 in the form to
  look for devices nearby and pick one; a device is paired the first time,
  and if it asks for a code the PicoCalc shows the number to type or
  compare. Bluetooth needs a Pico 2 W.

Telnet sends everything, passwords included, as it is typed, so use it
only on a network you trust; SSH encrypts the whole session. Telnet, SSH
and raw TCP need a Pico 2 W on Wi-Fi; a serial port works on any PicoCalc.
