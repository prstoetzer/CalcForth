\ net.fs -- a menu of the programs that use the Internet: the weather,
\ news, stock prices, Wikipedia and a web browser for text. They need a
\ Pico 2 W with Wi-Fi (set it up once with WIFI-SETUP at the prompt);
\ without it they show what they last fetched.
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
  ," weather" ," Weather" ," now, by the hour, for a week"
  ," news" ," News" ," headlines and stories from feeds"
  ," stocks" ," Stocks" ," prices and charts"
  ," wiki" ," Wikipedia" ," find and read articles"
  ," browser" ," Web browser" ," pages as text, links by number"
  0 C, 0 C, 0 C,

: NET ( -- )  NET-MENU S" apps/net/" S" Internet" LAUNCHER ;
