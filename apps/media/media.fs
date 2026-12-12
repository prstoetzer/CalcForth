\ media.fs -- a menu of the programs for music, pictures, videos and
\ books: a player for MOD, MIDI, MP3 and WAV files, a piano, a tracker
\ for writing MOD songs, a drawing
\ program, a picture viewer, a video player and a book reader.
\   INCLUDE apps/media/media.fs   then   MEDIA
\ Each program is loaded from the SD card when chosen and forgotten when it
\ ends. Each can also be loaded on its own: INCLUDE apps/media/music.fs  MUSIC
\ They look for their files in folders at the top of the card: music,
\ pictures, videos and books.

\ The libraries the programs use are loaded with the menu (see tools.fs)
REQUIRE apps/lib/require.fs
REQUIRE apps/lib/screen.fs
REQUIRE apps/lib/browse.fs
REQUIRE apps/lib/launch.fs
DECIMAL

CREATE MEDIA-MENU
  ," " ," Sound" ," "
  ," music" ," Music" ," MOD, MIDI, MP3 and WAV files"
  ," piano" ," Piano" ," play, record, keep as MIDI"
  ," tracker" ," Tracker" ," write MOD songs, pattern by pattern"
  ," " ," Pictures and videos" ," "
  ," pictures" ," Pictures" ," JPEG, PNG, GIF and BMP"
  ," paint" ," Paint" ," draw, and keep as BMP"
  ," videos" ," Videos" ," AVI files: Motion JPEG"
  ," " ," Reading" ," "
  ," books" ," Books" ," EPUB books and text"
  0 C, 0 C, 0 C,

: MEDIA ( -- )  MEDIA-MENU S" apps/media/" S" Media" LAUNCHER ;
