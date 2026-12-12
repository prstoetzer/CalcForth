\ net.fs -- a menu of the programs that use the Internet: the weather,
\ news, stock prices, Wikipedia, a web browser for text, a Gopher client,
\ a terminal (telnet and SSH), sharing the SD card's files with a browser,
\ and the radio programs that fetch spots and space weather.
\ They need a Pico 2 W with Wi-Fi (set it up once with WIFI-SETUP at the
\ prompt); without it they show what they last fetched.
\   INCLUDE apps/net/net.fs   then   NET
\ Each program is loaded from the SD card when chosen and forgotten when it
\ ends. Each can also be loaded on its own: INCLUDE apps/net/weather.fs  WEATHER

\ The libraries the programs use are loaded with the menu (see tools.fs)
REQUIRE apps/lib/require.fs
REQUIRE apps/lib/screen.fs
REQUIRE apps/lib/text.fs
REQUIRE apps/lib/view.fs
REQUIRE apps/lib/json.fs
REQUIRE apps/lib/web.fs
REQUIRE apps/lib/time.fs
REQUIRE apps/lib/segment.fs
REQUIRE apps/lib/maidenhead.fs
REQUIRE apps/lib/launch.fs
DECIMAL

CREATE NET-MENU
  ," " ," On the Internet" ," "
  ," net/weather" ," Weather" ," now, by the hour, for a week"
  ," net/news" ," News" ," headlines and stories from feeds"
  ," net/stocks" ," Stocks" ," prices and charts"
  ," net/wiki" ," Wikipedia" ," find and read articles"
  ," net/browser" ," Web browser" ," pages as text, links by number"
  ," net/gopher" ," Gopher" ," menus and text, the old way"
  ," net/terminal" ," Terminal" ," telnet, SSH, serial and Bluetooth"
  ," net/share" ," Share files" ," the SD card in a browser, over Wi-Fi"
  ," net/sftp" ," SFTP" ," files on another computer, over SSH"
  ," net/mail" ," Send mail" ," write an email and send it"
  ," net/mqtt" ," MQTT" ," hear and publish on a broker"
  ," net/chat" ," AI chat" ," talk with a language model"
  ," world/quakes" ," Earthquakes" ," the latest, on a map"
  ," " ," Amateur radio" ," "
  ," radio/spacewx" ," Space weather" ," flux, Kp, X-rays, solar wind"
  ," radio/dxcluster" ," DX cluster" ," spots by band, on a map"
  ," radio/spots" ," POTA and SOTA" ," who is on the air outdoors"
  ," radio/psk" ," PSKReporter" ," who has heard you"
  ," radio/aprs" ," APRS" ," stations near you, messages"
  0 C, 0 C, 0 C,

: NET ( -- )  NET-MENU S" apps/" S" Internet" LAUNCHER ;
