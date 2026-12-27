# Download Windows 11 directly from Microsoft

**As of:** 26-12-2026 06:25:46

## Topic
Nils wished for a download on the "Windows ISO" page that fetches the ISO directly from Microsoft through WUT. Last part for 0.7.0.

## Cause
- The ISO link on Microsoft's website has bot detection. WUT does not bypass it.
- The way of the Media Creation Tool works without signing in. But it delivers an ESD, not an ISO. So WUT builds the installation medium itself.

## Solution
- **Choice:** "Download" next to "Choose file". Language and x64 or ARM64 are preselected as in Windows. Version, build, size, needed and free space, target, license notice and link to the license terms are in the same window. The way through Microsoft's website stays.
- **Catalog:** WUT asks Microsoft's update service for `products.cab`, checks size and SHA-256 and reads the list. Only fixed values are sent along, nothing about the PC. Offered are the 38 languages for x64 and ARM64, no editions for companies or China.
- **Download:** Only hosts of Microsoft, checked on every redirect. Progress with speed and remaining time. Pausing and continuing also works after restarting WUT, WUT bridges short dropouts itself. If Microsoft has changed the file, the download starts anew. The ESD is only used after passing the checksum and stays locked against changes while building.
- **Building:** WUT reads which image is what from the description in the ESD. `wimgapi.dll` from Windows repacks: `boot.wim` (Windows PE and setup, setup starts) and `install.wim` with all editions. Nothing is mounted. A small reader of our own reads the setup medium directly into the ISO. At the end the same check runs as for every chosen ISO.
- **Afterwards:** Only the ISO remains, it is selected right away. If building fails, the download is kept.

### Own decisions
- `install.wim` with LZX instead of `install.esd`: Packing as ESD took four times as long in the trial and needs several GB of memory. Microsoft does it this way in the official ISO too. The ISO is therefore 9.4 GB in size.
- Space: four times the download size, so about 25 GB (6.3 to 6.7 GB download depending on the language, shown in WUT as 5.9 to 6.2 GB).
- WUT rejects target folders with more than 190 characters before the download, otherwise only building could fail at the limit of 260 characters.
- The folder "Downloads" is suggested. The PC stays awake, the screen may turn off. While building, WUT runs with lower priority.
- During the download all pages stay usable, tweaks can be applied too. Only the update of WUT waits.
- The large button stays "Choose file".

### Found along the way
- **IMAPI:** The ISO writer of Windows always uses the same names in the temp folder. Two operations at once failed with 0xC0AAB138, also with the already existing function "Create ISO". Every operation now has a folder of its own, and creating is briefly repeated on exactly this error.
- **Test for AMD Software:** It depended on whether the program is installed on the PC, and how fast reading was. A fixed detection now applies for this test. The same thing is checked.

## Sources
- Microsoft Learn: the pages about `wimgapi` (Windows Imaging Interface). License page of Microsoft.
- Answers of the service and the structure of real files, read through partial requests of a few MB. No foreign code.

## Changed files
- New: src/IsoLaden.cs, src/IsoLadenSeite.cs, tests/DownloadTests.cs, tests/TestWim.cs
- Changed: src/Iso.cs, src/IsoSeite.cs, src/Fenster.cs, src/Seiten.cs, src/Direkt.cs, src/Stil.xaml (choice list), tests/Tests.cs, tests/ZugangTests.cs
- Texts: README.md, README.de.md, webseite/index.html, webseite/changelog.html, webseite/de/index.html, webseite/de/neuerungen.html

## Tests
- 40391 quick checks passed, 0 failed, started from PowerShell. All 16 picture runs without errors, at most four at once. After the last small change the eight picture runs that show the dialog ran once more.
- New, with a local server: catalog good, damaged, wrong digest, unknown structure, foreign host; redirects, wrong checksum, cancellation, continuing, changed file, server without partial requests, too little space, FAT32. Whole build from small self-created ESDs for x64 and ARM64, plus eight unexpected contents. Everything in both languages. Only this part: `Tests.exe iso`.
- Two expectations in existing tests adapted: the renamed button "Microsoft website" and the number of borders on the page because the first section now has two cards.
- Once for real with WUT's code: catalog with 76 editions read. The real descriptions for x64 (6 editions) and ARM64 (3 editions) result in the right build plan. The real directory of the setup medium (1068 files) contains all boot files.
- Normal build 0.7.0 and `webseite/pruefen.sh` pass, only the known placeholders are open. Looked at pictures in all three styles.

## Trial with the real file
x64 German, build 26300.10251, 6558350982 bytes, SHA-256 checked ourselves. Built with the same code as in the app, without admin rights and without network.
- **Duration:** 6 minutes 11 seconds on this PC (checking 3 s, setup files and `boot.wim` 38 s, editions 325 s, writing and checking the ISO 5 s). It takes longer on slower PCs.
- **Space:** at most 25.4 GB, calculated from the file sizes: download 6.6, repacked parts 9.4, new ISO 9.4. WUT demands 26.2 GB, so the margin is tight but enough. Measured on the drive it was 21.1 GB, the measurement every half second probably missed the peak at the end. Memory at most 0.45 GB.
- **Result:** 9412870144 bytes, six editions (Home, Home N, Education, Education N, Pro, Pro N), passes WUT's check. Only the ISO remained.
- **Content:** All 13012 contents in `boot.wim` and all 99197 in `install.wim` unpacked and the SHA-1 recalculated, 0 faulty.
- **Comparison with an official ISO** (x64 German, older build 26300.9457): same boot entries for BIOS and UEFI, `boot.wim` with the same two images and start at number 2, `install.wim` in the same format. 1110 of 1167 entries are bit-identical, among them `etfsboot.com`, `efisys.bin`, `bootmgr` and `setup.exe`. Only there is `__chunk_data`, only in our own ISO are statements of origin (`_manifest`, `provenance`), `product.ini` and `udiapiclient.dll`. The official ISO has ten editions, the ESD only six.

## Not checked
- The real download with WUT itself. The file came through another session, the download in WUT only ran against the local test server.
- Whether the finished ISO starts and Windows Setup runs through. No ISO was started.
- ARM64 and other languages with a real file.
- With administrator rights: The tests ran without, WUT itself runs with them.
- A real speech output. Names and messages for screen readers are checked.

## Steps for Nils
1. Really download once in WUT: "Windows ISO", "Download". About 26 GB must be free.
2. In between, pause once, close WUT and continue.
3. Start the ISO in a virtual machine and install Windows up to the desktop. Ideally before the release of 0.7.0.

## Commits
- 28591ae Windows ISO: download Windows 11 from Microsoft and build the ISO
- 982fe06 Website and README: Windows 11 download
- dcaddc5 Windows ISO: reject overlong target folders before downloading, more precise build time
