# OpenBoardView, C# edition (early)

A rewrite of OpenBoardView in C# with Avalonia. The C++ program in `../src` is unchanged.

Works so far:

- BRD, BRD2, GenCAD (.cad) and FZ files. Encrypted FZ files need your key, entered under Settings.
- Part outlines, part and net lists, finding a part or net by name, selecting a pin to show its net.
- Pan, zoom, rotate and flip, recent files, drag and drop.
- The Mica backdrop on Windows 11.

Not ported yet: the other file formats (including the other kind of .cad), annotations, settings, keybindings,
background images and the PDF link.

```
dotnet run --project tests/OpenBoardView.Tests
dotnet run --project src/OpenBoardView.Desktop -- samples/demo.brd2
```

The files in `samples` are made-up test boards.
