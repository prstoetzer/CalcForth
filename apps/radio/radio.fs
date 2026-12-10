\ radio.fs -- a menu of the radio programs: on the air, propagation, spots
\ from the Internet and the station. Each is loaded from the SD card when
\ chosen and forgotten when it ends, so they all fit in a Pico's memory.
\   INCLUDE apps/radio/radio.fs   then   RADIO
\ Each can also be loaded on its own: INCLUDE apps/radio/swr.fs  SWR
\ My station keeps your callsign, grid square and logins for the others.

\ The libraries most of them use are loaded with the menu (see tools.fs)
REQUIRE apps/lib/require.fs
REQUIRE apps/lib/form.fs
REQUIRE apps/lib/radio.fs
REQUIRE apps/lib/maidenhead.fs
REQUIRE apps/lib/station.fs
REQUIRE apps/lib/launch.fs
DECIMAL

CREATE RADIO-MENU
  ," " ," On the air" ," "
  ," logbook" ," Logbook" ," QSOs, dupes, POTA and SOTA, ADIF"
  ," callsign" ," Callsigns" ," country, zones, beam; QRZ.com"
  ," bands" ," Band plan" ," US bands and who may use them"
  ," cw" ," Morse code" ," Koch trainer, callsigns, keyer"
  ," grid" ," Locators" ," distance, bearing, sunrise"
  ," " ," Propagation" ," "
  ," muf" ," MUF" ," the bands open by the hour"
  ," spacewx" ," Space weather" ," flux, Kp, X-rays, solar wind"
  ," eme" ," Moonbounce" ," the Moon, Doppler, path loss"
  ," " ," Spots (Pico 2 W)" ," "
  ," dxcluster" ," DX cluster" ," spots by band, on a map"
  ," spots" ," POTA and SOTA" ," who is on the air outdoors"
  ," psk" ," PSKReporter" ," who has heard you"
  ," aprs" ," APRS" ," stations near you, messages"
  ," " ," Station" ," "
  ," setup" ," My station" ," callsign, grid, logins"
  ," antenna" ," Antennas" ," dipoles, verticals, loops"
  ," swr" ," SWR and coax" ," mismatch and feed-line loss"
  ," lmatch" ," L networks" ," matching a load"
  ," power" ," Power and dB" ," dBm, volts, S units, noise"
  ," path" ," Radio paths" ," path loss, link budget, horizon"
  ," rfexp" ," RF exposure" ," FCC limits and safe distances"
  0 C, 0 C, 0 C,

: RADIO ( -- )  RADIO-MENU S" apps/radio/" S" Radio" LAUNCHER ;
