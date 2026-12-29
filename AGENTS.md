# AGENTS.md

SECS/GEM (SEMI E5, E30, E37) on .NET 10, on top of [secs4net](https://github.com/mkjeff/secs4net). `SecsGemServer` is the equipment side, `SecsGemClient` is the host side. Read `README.md` for how users see the library.

## Build and test

```sh
dotnet build
dotnet test                                    # all of it, about a minute
dotnet test --filter "FullyQualifiedName~Trace" # one area
```

- The E2E tests talk to an independent Python peer (`SecsGem.NetCore.Test/E2E/peer.py`). They are skipped unless `SECSGEM_PYTHON` points to a Python with `E2E/requirements.txt` installed. CI sets it (see `Dockerfile`) and then a missing package fails the run.
- CI is `docker build .`: restore, build, test, pack. A tag also pushes the package to NuGet.
- The build has no warnings, keep it that way. Missing XML comments (CS1591, CS1573) are allowed.

## Layout

| Path | What |
| --- | --- |
| `SecsGem.NetCore/SecsGemServer.cs`, `SecsGemClient.cs` | The two sides, `SecsGemPeer.cs` is what they share |
| `Contract/` | What the user implements, every method optional, with the data passed to it: `Server/ISecsGemEquipment`, `Client/ISecsGemHost`, and `ISecsGemHandler` for both |
| `Handler/Server/Handler/Sx/`, `Handler/Client/Handler/Stream/` | One class per message |
| `Connection/` | One HSMS session on secs4net (`HsmsLink`), and the conversion to and from our messages |
| `Message/` | `SecsMessage`, `SecsValue` and `SecsId`, the wrapper around secs4net items (`ItemHelper`) |
| `Function/` | Messages the user sends (`GemServerFunction`, `GemClientFunction`) and the logic behind them (`TraceRunner`) |
| `Feature/` | What the equipment has: variables, events, reports, alarms, commands |
| `State/` | Connection and control state |
| `Storage/` | SQLite: host settings (`ServerSettings`) and the spool |
| `Standard/` | What the SEMI standards define: ack codes (`SECS_RESPONSE.HCACK`, `TIAACK` and so on), item and time formats, the GEM variables and events |
| `SecsGem.NetCore.Example/` | An etch tool and a factory host, keep it building and in line with the README |

Folders are for us, namespaces for users: everything is in `SecsGem.NetCore`, so one `using` is enough. Only `Handler/` has its own, `SecsGem.NetCore.Handler`, needed only to write a handler, and `Extension/` is in `Microsoft.Extensions.DependencyInjection` so `AddSecsGem` needs no `using`. A new folder gets no namespace of its own.

## Adding a message handler

- One class in `Handler/Server/Handler/S<stream>/SecsGemServerHandlerS<s>F<f>.cs`, deriving from `SecsGemServerStreamHandler`, with `[SecsGemStream(s, f)]` and `[SecsGemFunctionType(...)]`.
- A handler that calls user code gets `[SecsGemLane(...)]`: `Parallel`, or the lane of what it changes (`Constants`, `Terminal`, `Clock`, `ProcessPrograms`) to run one at a time. Override `Busy` with the ack that says busy. Without a lane it runs in line, which is only for library state.
- The function type decides when the message is allowed: `Communication` once connected, `ReadOnly` and `Configuration` online, `Operation` online remote only. Host settings are stored by `Feature.Edit` itself, before the change is used, so a handler only has to edit.
- If the handler throws, the host gets S9F7 and the error is reported, so a malformed message needs no extra checks. Do check anything the host chooses (counts, sizes, ids) and answer with the ack code for it.
- Use the enums in `SECS_RESPONSE` for ack codes, not bare numbers. Add a missing one there.

## Rules that are easy to break

- secs4net stays in `Connection/` and `Message/`. Everything else reads and builds bodies with `SecsValue`, whose reads throw `SecsValueException` for a wrong shape. A reply that throws that is the other side's fault (`SecsGemTransactionException.Guard`), anything else is ours: do not catch more to blame the peer.
- Anything from the network is untrusted. Put a limit on what the host can make the equipment keep or do (see `TraceRunner`: number of traces, values per message, buffered bytes).
- User code (`ISecsGemEquipment`) can block, throw or run at the same time as other calls. Do not call it under a lock, and document what happens if it throws (see the table in the README).
- Call user code only through `CallAsync` with a fallback or `NotifyAsync`. They give each call its DI scope and report what it throws. That is why the equipment and the host are only given to the constructor.
- Messages are dispatched one at a time in order, and receiving never waits: past `SecsGemOption.MaxRunningHandlers` the host gets the handler's `Busy` reply right away. Every handler counts, except `Communication` ones in line.
- Only what the host set up is stored: reports, links, enabled events and alarms, constants, spooling. Traces are not stored. Update `ServerSettings` and the README together.
- A public API change also means updating the README and the example.

## Code style

- C# with `Nullable` off and implicit usings. Follow the file you are in.
- Comments say why, in short plain sentences, without filler. XML docs on public members say what the caller has to know, such as when it throws and what is sent.
- No new dependencies without a good reason. The library uses Secs4Net, Microsoft.Data.Sqlite and Microsoft.Extensions.Hosting.Abstractions.
- Line endings: `.gitattributes` makes them LF everywhere, except the `.sln`. Git converts on commit, so an edit needs no care for them.

## Tests

- NUnit 3. Tests that use the network derive from `SecsGemTestBase`, which starts a server and a client on a free port. Fakes for the equipment and the host are in `Helper/Fakes.cs`.
- Wait until a condition holds (like `TaskHelperWait` in `GemTest`), don't sleep for a fixed time and hope.
- A change in behavior gets a test, a bug fix gets one that fails without the fix. `AdversarialTest.cs` collects hosts and equipment that try to break the library.

## Commits

- Short imperative subject, saying what changes for the user: "Refuse impossible recipes in the example", "Send data variables with their event".
- Work on a branch, `master` is the main one.
- Commit by yourself, without asking, once a change builds and its tests pass. One commit per change, not pushed.
