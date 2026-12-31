// Browsers give pages no crypto.subtle over plain http (except from localhost), and .NET's loader refuses to start without
// it, though it does without later on. So there is one to be seen while the loader is read, and then it goes again.
const isMissing = globalThis.crypto && !globalThis.crypto.subtle;

if (isMissing) {
  Object.defineProperty(globalThis.crypto, 'subtle', { value: {}, configurable: true });
}

const { dotnet } = await import('./_framework/dotnet.js');

if (isMissing) {
  delete globalThis.crypto.subtle;
}

const runtime = await dotnet.withDiagnosticTracing(false).create();
const config = runtime.getConfig();

// The page's address: the app reads its parameters from the query string.
await runtime.runMain(config.mainAssemblyName, [globalThis.location.href]);
