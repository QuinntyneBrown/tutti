# Station package

This folder is an additional NuGet source for all backend projects, including tests.
The node pins [Tutti.Station.Messages 1.4.0](https://github.com/QuinntyneBrown/tutti-protocol/tree/746083604852f09cbd1cad26faa86bcf8d8589ec/generated/packages).
To upgrade, replace the archive with the next generated NuGet package, update the exact
version in `src/Tutti.Node/Tutti.Node.csproj` under `backend`, and run `npm test` at the repository root.
