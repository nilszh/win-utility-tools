# "Windows ISO" page (0.6.0)

**As of:** 25-12-2026 21:50:58

## Topic
The last open point from the mock-up: create our own installation medium for Windows 11 from an original ISO.

## Solution
- **Choose the original:** WUT does not download an ISO, the button opens Microsoft's page. A reader of our own for UDF reads the file read-only, without mounting it. It shows name, size and editions. WUT rejects Windows 10, Windows Server, damaged and already customized ISOs with a reason.
- **Customize:** leave out apps, drivers of this PC, queued tweaks, as in the mock-up.
- **Create:** Windows' own interface IMAPI2FS builds the new ISO. The files flow directly from the old to the new one, nothing is unpacked. install.wim stays unchanged. The new ISO starts through UEFI and BIOS, on ARM only through UEFI.
- **Answer file** (`Autounattend.xml`): Apps and settings for the whole PC run during the installation, personal settings at the first sign-in. It chooses no disk, contains no password and no product key, bypasses no requirements and only switches something off if exactly this tweak is queued.
- **Drivers:** `pnputil /export-driver` into the folder `$WinPEDriver$`. Windows Setup reads it by itself.
- **Safety:** Writing goes to a working file next to the target. It only gets the right name after the check. On cancellation or an error only what WUT created itself is deleted. Source and target must not be the same file, also not through a hard link. Existing targets are only replaced after a confirmation.

### Error found by the tests
With a boot image of exactly 1.44 MB, IMAPI switches to floppy disk. Microsoft's `efisys.bin` is exactly that size too. WUT switches this off again afterwards.

### Deviations from the mock-up
- **No USB stick:** WUT should not erase disks. Instead the page explains how to continue.
- **Disk space:** What is needed is about the size of the ISO instead of 20 GB because nothing is unpacked.

## Changed files
src/Iso.cs (new), src/IsoSeite.cs (new), src/Fenster.cs, src/Kern.cs, src/Seiten.cs, tests/Tests.cs, README.md, README.de.md, webseite/ (index.html, changelog.html, de/index.html, de/neuerungen.html)

## Tests
- 9102 checks passed, 0 failed. All eight picture runs (technik, win, kompakt, ablauf, also with `-de`) without errors.
- Small test ISO created ourselves: new ISO built, mounted read-only by Windows, all checksums the same, unmounted again. Both boot entries checked.
- Once with a 5 GB file: content the same.
- Click run on the page: wrong ISO, selection, confirmation, creating, replacing, cancelling, lack of space, source as target.
- Normal build with 0.6.0 and `webseite/pruefen.sh` pass.

## Not checked
- A real ISO from Microsoft. So far the reader only knows ISOs that Windows itself created.
- Starting and installing from the new ISO, also on ARM. So also not whether apps, tweaks and drivers really arrive in Windows Setup.
- The real driver export, it is simulated in the tests. According to reports, single drivers can disturb the setup from 24H2 on (error 0x80070103).
- Windows may later reinstall some apps by itself.

## Steps for Nils
1. Before the release, create a new ISO from a real Windows 11 ISO and install it in a virtual machine, first without, then with tweaks.
2. Approve the push and version 0.6.0. Before that, enter the date in `webseite/changelog.html` and `webseite/de/neuerungen.html`.

## Commits
- e4717d8 Add the Windows ISO page
- 4e4abd8 Website: 0.6.0 changelog, download version, and Windows ISO feature
