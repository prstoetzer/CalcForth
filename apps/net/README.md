# Internet

Programs that fetch from the Internet: the weather, news, stock prices,
Wikipedia, a web browser for text, a Gopher client, a terminal for
other computers and devices (telnet, SSH, serial ports and Bluetooth, with
file transfers), the SD card shared on the network, SFTP, email, MQTT and
a chat with a language model; the menu also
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
headings, paragraphs and lists, with the links numbered. **Tab** and **\`**
choose the next and the last link; Enter follows it, or type a link's
number and Enter; Backspace goes back. **G** goes to an address, **W**
searches the web (with [Marginalia](https://marginalia-search.com), or
another engine set with `SEARCH-WITH address` in `apps/net/browser.cfg`),
**A** adds a bookmark, **I** shows the address, **R** loads the page again,
and **H** goes to the bookmarks. Forms work: choose a field, Enter types
into it, and its button sends it.

Pictures in a page are links of their own, shown by their descriptions
(`[picture: ...]`; tiny ones, such as spacers and icons, are left out):
follow one and the picture fills the screen, PNG, JPEG, GIF or BMP, with
**S** to keep it in `/pictures` and any other key to go back. A link to a
picture opens the same way. It runs no JavaScript, so pages made by scripts
show little; sites with a text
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
it offers **C** to carry on, **D** to disconnect, **L** to change the
size of the letters, which tells the other computer the new number of
rows and columns, and **S** and **R** to send and receive files.

**File transfers** go over the connection in use, of any kind: ZMODEM,
YMODEM, XMODEM, Kermit, or plain text (a file typed out line by line, or
what comes captured into a file). **S** chooses a file on the card and the
protocol, **R** the protocol to receive with; files received go into
`/downloads`. When the other computer starts ZMODEM or Kermit itself (`sz
file` or `kermit -s file` in its shell), the transfer starts without a
key. Esc stops a transfer. On a computer, `lrzsz` gives `sz` and `rz`, and
C-Kermit gives `kermit`.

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

## Share files

![Sharing the card, with a made-up PIN](images/share.png)

`SHARE` lends the SD card to other computers on the same Wi-Fi network,
while it runs. The screen shows an address and a PIN: open the address in
a web browser, give the PIN as the password (with any name), and the
card's folders are there, to download files from, upload files to (as many
as are chosen, or dropped on the page), make folders, rename and delete.
The same works over SFTP, for `sftp`, `scp`, FileZilla, WinSCP or
Cyberduck: `sftp picocalc@address`, with the PIN as the password. Its key
is made the first time and kept in `/forth/ssh_host_key`; the screen shows
its fingerprint, to check against what `sftp` shows the first time. Esc
stops sharing.

Programs can use the web side too, with the PIN as the password (`curl -u
:PIN http://address/files/forth/`): `GET /files/path` gives a file, or a
folder's list as JSON; `PUT /files/path` writes the request's body as that
file, making its folders; `DELETE /files/path` removes a file or an empty
folder; `POST /mkdir/path` makes a folder, and `POST
/rename/path?to=/new` renames or moves. `tools/picocalc.py` on a computer
uses it (`--wifi address --pin PIN`). `S" 4711" SHARE-PIN` in
`autoexec.fs` keeps one PIN instead of a new one each time. Anyone on the
network who has the PIN can change the card, so share it on networks you
trust.

## SFTP

`SFTP` reaches the files on another computer over SSH, as a computer's
`sftp` does: its folders as a list, **Enter** to open a folder or fetch a
file, **G** to fetch, **P** to send a file from the card, **R** to rename,
**D** to delete, **N** to make a folder, and **L** to choose the card's
folder that fetched files go into. Backspace or Left goes up a folder. The
computer's key is checked against `apps/net/known_hosts`, as the Terminal
checks it; the computer, port, user and folder are kept in
`apps/net/sftp.cfg`, and the password is asked for each time.

## Send mail

`MAIL` writes an email and sends it through your mail server, as a mail
program does (SMTP over TLS, port 465). **Enter** asks whom to send it to
and the subject, and opens the text editor on the draft
(`apps/net/mail-draft.txt`: save with Ctrl+S, then Esc); then **Y** sends
it, asking for the password. The draft is kept until it has gone, and **D**
sends it again. **O** sets the server, its port, the login and your
address, kept in `apps/net/mail.cfg`; the password is not kept. Many mail
services want an app password for this rather than your own.

## MQTT

![Made-up messages from a home's sensors](images/mqtt.png)

`MQTT` shows what is published on an MQTT broker (Mosquitto, Home
Assistant's, a public one) as it comes, and publishes from the keyboard:
**S** listens to another topic (`#` and `+` match any part), **P**
publishes a message, **O** sets the broker, **C** clears the list. The
broker, its port, the client's name, a login and the topic are kept in
`apps/net/mqtt.cfg`, the password too, as it is typed.

## AI chat

![A question and a made-up answer](images/chat.png)

`CHAT` talks with a large language model: one on a computer of your own,
through Ollama, LM Studio or llama.cpp's server, or a service with
OpenAI's chat API (OpenAI, Groq, OpenRouter). Type a question and Enter;
the answer follows, and the next question carries on the conversation.
**C** starts a new one, the arrows and PgUp and PgDn go back through it,
and **O** sets the server's address, the model, a key, and what the model
is told first. The settings are kept in `apps/net/chat.cfg`, the key too,
as it is typed: keep that in mind if the card is passed around.

