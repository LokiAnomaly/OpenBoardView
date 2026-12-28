# OpenBoardView, C# edition (early)

A rewrite of OpenBoardView in C# with Avalonia. The C++ program in `../src` is unchanged.

Works so far: opening BRD, BRD2, GenCAD (.cad) and FZ files (encrypted ones need your key, entered under Settings), pan, zoom, rotate, flip, selecting a pin to show its net, and finding a
part or net by name. Windows 11 gets the Mica backdrop.

Not ported yet: the other file formats (including the other kind of .cad), part and net lists, part outlines, annotations, settings, keybindings,
background images and the PDF link.

```
dotnet run --project tests/OpenBoardView.Tests
dotnet run --project src/OpenBoardView.Desktop -- samples/demo.brd2
```

The files in `samples` are made-up test boards.
