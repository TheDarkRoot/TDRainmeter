TDRainmeter - TheDarkRoot desktop package
Author: TheDarkRoot   Version: 127.0.0.1   License: Creative Commons BY-NC-SA 4.0 (Attribution-NonCommercial-ShareAlike)

SETUP
  Zip package: Double-click "TDRainmeter Kurulum.cmd" and answer the questions. The first one is the language. Old panels are not deleted, they are backed up.
  Rainmeter package (.rmskin): double-click the file and press Install; in the window that opens choose the language, the color and qBot, then press INSTALL. Old panels are moved to Skins\@Backup; notes and settings come back.
  With portable Rainmeter, drag the .rmskin file onto SkinInstaller.exe in the Rainmeter folder.
  To arrange the panels again later: Rainmeter > Manage > TheDarkRoot > Setup > TDRainmeter Kurulum.ini > Load.

SETTINGS
  Right-click any panel and choose Settings, or press the gear in the Up Time panel.
  The theme color, sizes (XS, S, M, L, XL), center, music bar, layout and language are changed there.
  Language: Settings > LOOK > LANGUAGE. One click switches between Turkish and English.

PANELS (under Skins\TheDarkRoot)

  AI\AI Core\AI Core.ini
      The AI core in the exact center of the screen. Its ring (Rings, Lines, Rhythm, Particles) and its center (Cloud, Clock, Globe, Radar, Wolf, Cover, Matrix) are chosen separately; a part set to Auto changes by itself with the tempo of the music. It reacts to music, its color shifts toward a warning when the PC gets hot, and it speeds up while the AI window is answering. Clicks pass through it and it has no right-click menu.

  Audio\Music Bar\Music Bar.ini
      Music bar above the taskbar. Its height follows the level of the app that is playing. It has six styles: Blocks, Bars, Mirror, Wave, Dots, Line. Its color comes from the theme or from the cover of the playing track. The choices are in the Settings panel. Clicks pass through it.

  Audio\Volume\Volume.ini
      Horizontal volume panel that fits under the hardware panel. It has buttons for mute, microphone mute, switching speakers/headphones, plus and minus. The mixer button switches the bar from the Windows volume to single apps. Click the bar to jump to that level; the mouse wheel changes it by two.

  Desktop\ID Card\ID Card.ini
      TheDarkRoot ID card. Computer name, project and internet status alternate with local IP, VPN and weather; Kali commands are typed and erased next to an animated hacker. Clicking the command bar opens a terminal that runs informational commands such as ping, ipconfig and tracert; the result also appears on the card. The wolf waves while the mouse is over it, and now and then its eyes glow; clicking it opens This PC.

  Desktop\Notes\Notes.ini
      Code and note panel with four tabs and syntax colors. The text scrolls slowly and stops while the mouse is over it. A click opens Notepad, and the copy button copies the whole note. The right-click menu has search in notes and an encrypted note opened with a password. The notes are in Notes.txt, Notes 2.txt, Notes 3.txt and Notes 4.txt in this folder.

  Launchers\Multimedia\Multimedia.ini
      Six folder shortcuts and the number of items in them. The round button opens two more pages: 18 website shortcuts and recently opened files. Folders and websites are changed in Settings\Shortcuts.inc.

  Media\YouTube Player\YouTube Player.ini
      Advanced player panel. Besides YouTube and YouTube Music it recognizes programs such as Spotify, Media Player, foobar2000, AIMP, Winamp, VLC, MPC-HC and PotPlayer. Cover and rhythm for music, live picture for movies. The round button opens the lyrics or movie info, history, favorites and radio pages. The file button plays a movie with its subtitles in the panel. Movie mode, sleep timer and music style are in the right-click menu.

  System\Drives\Drives.ini
      Usage ring, free and used space, health, and read and write speed graph of four drives. The Windows drive carries a SYSTEM badge; after a few days it also estimates when the drive will be full. The round button opens two more pages: 18 program shortcuts and the largest folders. It never deletes temporary files without asking. Its settings: Settings\Shortcuts.inc.

  System\Hardware Monitor\Hardware Monitor.ini
      Hardware panel at the top edge. Processor, memory and graphics card usage. Temperature, clock speed, fan speed and FPS are read from the HWiNFO Gadget output. The round button below shows the five programs using the most resources and a 24-hour temperature graph; the cross button closes a program after asking.

  System\Power\Power.ini
      How long the PC has been running. Buttons: shut down, restart (30-second countdown), sleep, lock, scheduled shutdown (15, 30, 60, 120 minutes), cancel. In focus mode it shows the time left. The eight colors below change the theme of the whole desktop, and the gear button opens the Settings panel.

  System\Recycle Bin\Recycle Bin.ini
      Number of files in the Recycle Bin and their total size. OPEN opens the bin, 30 DAYS+ deletes items older than a month after asking, EMPTY empties it with the Windows confirmation window.

  qBot\Speed\Speed.ini
      qBot speed panel. Download and upload graph of the last 24 hours, average and peak speeds, and speed limits applied directly. The round button opens the ready speed modes, then the time-based speed schedule.

  qBot\Network\Network.ini
      qBot network panel. Seven days of traffic, totals for yesterday, the week and the month, number of outages and a speed test. The round button opens the network actions, then the log of internet outages on this PC.

  qBot\Torrents\Torrents.ini
      qBot torrents panel. Live speed graphs, disk usage and the three most active torrents. Clicking the name of a finished torrent opens the movie in the player panel (needs the share path in Settings\Behavior.inc). The round button opens the bulk actions, then the torrent search and show tracking page.

  qBot\Server\Server.ini
      Panel of the device qBot runs on. Incoming and outgoing traffic, temperature, load, uptime, services, disks and RAM. The round button opens the service, disk and update actions.

  Audio\Lyrics\Lyrics.ini
      Karaoke on the desktop: the timed lyrics of the playing song scroll above the music bar, and the sung line fills from left to right. It gets the lyrics from the same place as the player panel (lrclib.net). Turned on in the Settings panel; clicks pass through it.

  Settings\Settings.ini
      Settings and tools of the whole package on four pages. Look: eight ready colors, custom color, wallpaper color, turning panels on and off, size, monitor, background, layout, language. Center: views, music bar, lyrics, profiles, named layouts. Behavior: night theme, game mode, boot scene, screensaver, notices, shortcuts, lights. Tools: search, clipboard, text and color from the screen, translation, focus, notes, maintenance, backup, repair.

  Setup\TDRainmeter Kurulum.ini
      Opens all panels in the chosen color, puts them in place, then closes itself. The language, the color and whether to open the qBot panels are chosen inside the panel.

SHARED FILES (under Skins\TheDarkRoot\@Resources)

  Settings\Theme.inc              Holds the color and the screen scale (1080p, 1440p, 4K, 5K, 8K). All panels read it from here.
  Settings\Language.inc           The language (Turkish or English).
  Languages\*.inc                Panel texts in both languages.
  Settings\Shortcuts.inc          Drives, folders, 18 program and 18 website shortcuts.
  Settings\AI Core.inc            The ring around the center (Cevre: 1 Rings, 2 Lines, 3 Rhythm, 4 Particles) and the center itself (Varyant: 0 Cloud, 5 Clock, 6 Globe, 7 Radar, 8 Wolf, 9 Cover, 10 Matrix); CevreOto=1 and Oto=1 follow the tempo.
  Settings\Behavior.inc           Profile, game mode, night theme, city, temperature warning, update repository, qBot share path.
  Settings\Hotkeys.inc            Keyboard shortcuts.
  Settings\Sizes.inc              Size of each panel: XS, S, M, L, XL.
  Settings\Layout.inc             Place of the columns (yanlarda = both sides, solda = left, sagda = right) and whether positions are locked or free.
  Settings\Music Bar.inc          Style of the music bar (1 Blocks, 2 Bars, 3 Mirror, 4 Wave, 5 Dots, 6 Line) and its color.
  Settings\qBot Menu - *.inc      Buttons on the actions page of the four qBot panels.
  Scales\*.inc                   Scale and image set for each screen and size.
  Themes\Blue, Green, Orange, Red.inc   Colors of the four themes that ship with the package. Purple, cyan, gold and white are generated on your PC during setup, a custom color when you choose it.
  AI Core\0-10.inc                 Line widths of the center views.
  qBot\Speed, Network, Torrents, Server.inc   Layout of the four qBot panels.
  Scripts\*.lua                   The script of each panel, with the same name. The English versions are in Scripts\English.
  Scripts\qBotBridge.ps1          Starts the qBot bridge; the actual code is in TDRHost.dll (QBot.cs).
  Scripts\qBot Connect.cmd        Asks for the qBot address, user name and password. The password stays encrypted on this PC only.
  Scripts\MediaBridge.ps1         Gets the playing track from the browser extension. Accepts connections only from extensions on this PC.
  Scripts\SystemBridge.ps1       Background helper: weather, audio device, temperature log, game mode, cleanup, shortcuts, notifications.
  Scripts\TDRHost.dll             Compiled code of the helpers and the qBot bridge. Its source is in the MediaHost, MediaExtra, SystemHost, SystemTools, SystemVisual, SystemQuick, SystemCommands, QBot and Language .cs files in the same folder.
  Manifest.txt, Repair.zip        For checking whether the files are intact and repairing a damaged panel.
  Scripts\YouTube Test.cmd        Checks every step of the player panel and writes the result.
  Settings\Player.inc             Whether the movie picture fits or fills.
  Browser Extension\             TDRainmeter Media: browser extension for YouTube and YouTube Music (Opera, Chrome, Edge).
  Player\index.html               Video player of the YouTube screen.
  Images\0.75, 1, 1.5, 2, 3       Panel images in five resolutions.
  Images\Buttons\*              Buttons and bars, drawn separately for every size.
  Fonts                           Fonts of the panels.

PLAYER PANEL
  Play music or a movie; the panel finds it by itself and shows the name of the program at the top. If several programs are open, the double-arrow button or the name at the top changes the source.
  Folder button: choose a movie or music and it plays right in the panel. Double-click the movie for full screen, Esc returns. Long movies continue where they stopped.
  Window button: takes the window of a player such as VLC off the screen so the movie stays only in the panel. Press it again or click the taskbar to bring the window back.
  Bars button: changes the music style (Blocks, Bars, Mirror, Wave, Dots, Line) both in the panel and in the music bar below. The wheel sets the player's volume.
  If the player's window is minimized, Windows stops the picture; use the window button instead of minimizing.
  VLC 3 gives no duration. For MPC-HC, turning on Options > Advanced > UseSMTC also enables duration and seeking. Protected streams (such as Netflix) appear black.

  Round button: lyrics or movie info, history, favorites, radio. The wheel scrolls the list. The star button adds what is playing to the favorites.
  Subtitles: an .srt file with the same name as the movie opens by itself.

PROTECTION OF YOUR SETTINGS
  A healthy copy of the settings and notes is kept in %LOCALAPPDATA%\TDRainmeter\ayar-kopyasi. If the PC shuts down suddenly and damages a file, it is restored by itself.

KEYBOARD SHORTCUTS (together with Ctrl+Shift+Alt)
  Space play, right and left arrow change track, up and down arrow player volume, O open file, F movie mode, M microphone, K audio device,
  H hide the panels, T next theme, C next center view, S Settings, L saved layouts, Y AI,
  A quick search, V clipboard history, R read text on the screen, P color picker, E translate or summarize the selected text, D focus mode, B terminal. Changed in Settings\Hotkeys.inc.

WHAT GOES TO THE INTERNET
  For lyrics the name of the playing track is sent to lrclib.net, and for movie info the name of the movie to Wikipedia (or themoviedb.org if you enter a key).
  For weather the city you typed goes to open-meteo.com, and for the radio list the country code goes to radio-browser.info. The internet check tries to connect to 1.1.1.1 and 8.8.8.8.
  To learn the song name on the radio you listen to, it connects to the station's own address. Light sync connects only to OpenRGB on this PC.
  Your questions in the AI window and the text you TRANSLATE / SUMMARIZE go to api.anthropic.com with your own key. The STATUS button also sends measurements and names of running programs, but asks you first.
  Covers and videos are loaded from YouTube. The update check asks github.com only if you write a repository in Settings\Behavior.inc. Nothing else is sent.

TOOLS (Settings > TOOLS)
  Encrypted note: its password is not stored anywhere; if you forget it, the note cannot be opened. Its file is Desktop\Notes\Secret.dat.
  Clipboard history: kept in memory only, deleted when the PC or Rainmeter closes.
  Text from the screen: uses Windows' own text recognition, the picture never leaves the PC.
  Internet: Windows asks for administrator permission to measure how much data programs use.
  Duplicate files: the ones you mark go to the Recycle Bin, and at least one of each group stays.
  Folder backup: copies only new and changed files, keeps their old versions, deletes nothing.
  Light sync: OpenRGB must be open and its SDK Server started.
  Repair: REPAIR fixes the panel selected on the LOOK page or the whole package. REPORT puts a zip without passwords, keys or addresses on the desktop.

YOUTUBE EXTENSION (Opera)
  Open opera://extensions, turn on Developer mode at the top right, choose Load unpacked and select this folder:
  Skins\TheDarkRoot\@Resources\Browser Extension

HWiNFO (for processor and graphics card temperature)
  Open it as Sensors-only. Sensor settings > HWiNFO Gadget > Enable reporting to Gadget.
  Tick "Report value in Gadget" for the processor temperature (AMD: CPU (Tctl/Tdie), Intel: CPU Package), GPU Temperature and GPU Clock.
  You can also tick the fan speed (CPU Fan), Framerate and the Drive Temperature lines of the disks; they appear in the hardware and HDD panels.

THIRD PARTY
  WebView2.dll (nstechbytes, RicardoTM) is under the MIT license, in @Resources\WebView2 LICENSE.txt.
  Fonts, online services and other notices are in @Resources\THIRD PARTY NOTICES.txt.
