import { dotnet } from './_framework/dotnet.js';

const runtime = await dotnet.withDiagnosticTracing(false).create();
const config = runtime.getConfig();

// The page's address: the app reads its parameters from the query string.
await runtime.runMain(config.mainAssemblyName, [globalThis.location.href]);
