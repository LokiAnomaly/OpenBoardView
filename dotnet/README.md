# OpenBoardView, C# edition (early)

A rewrite of OpenBoardView in C# with Avalonia. The C++ program in `../src` is unchanged.

Works so far:

- Altium text PCB and XZZPCB files (XZZPCB needs your key).
- A colour editor, interface scale and font size settings, and the cursor position and FPS under the board.
- Light or dark board colours, your own shortcuts, and import of the original's obv.conf.
- Background pictures per board side, and "find in PDF" with SumatraPDF.
- BRD, BRD2, BDV, BVR, BVR3, GenCAD and panel .cad, CST, ASC, FZ and CAE files. Encrypted FZ and CAE files need
  your key, entered under Settings.
- Notes on a board (right-click), stored like the original's, so existing ones show up.
- Mirroring, the net web, and keyboard controls.
- Part outlines, part and net lists, finding a part or net by name, selecting a pin to show its net.
- An info panel with the selected parts and their pins, pin names on the board, hover details and view switches.
- A menu that folds down to icons.
- Pan, zoom, rotate and flip, recent files, drag and drop.
- The Mica backdrop on Windows 11 while the window has the focus.

Not ported: searching from the PDF back to the board (the original's DDE link), and Linux's Evince link.

```
dotnet run --project tests/OpenBoardView.Tests
dotnet run --project src/OpenBoardView.Desktop -- samples/demo.brd2
```

The files in `samples` are made-up test boards.

## Licence

The C# edition, everything in this `dotnet` folder, is under the GNU General Public License version 3 (`LICENSE`).
It is based on OpenBoardView, which is under the MIT License; that notice is kept in `NOTICE.md`. The C++ program in
`../src` stays under its own MIT licence.
