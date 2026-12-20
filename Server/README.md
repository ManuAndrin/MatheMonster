# MatheMonster multiplayer prototype

This is the first transport/server foundation. It is intentionally separate from the Unity gameplay implementation.

## Requirements

- .NET 10 SDK
- Unity 6 for opening the Unity project and importing the embedded package

## Run the server

From the repository root:

```bash
dotnet run --project Server/MatheMonster.Server
```

The server listens on port 5080:
- Health check: http://localhost:5080/health
- WebSocket endpoint: ws://localhost:5080/ws

## Run the two-client smoke test

Keep the server running. Open a second terminal at the repository root:

```bash
dotnet run --project Server/MatheMonster.SmokeTest
```

The smoke test opens two WebSocket clients, creates a match, joins the second client, moves a sample ball, and passes the turn. It checks that both clients receive matching authoritative revisions.

## Important scope limitation

The sample board and move command are transport tests only. They are NOT MatheMonster's real board model, mathematical solver, or final gameplay rules. No existing Unity interaction code has been redirected through the server yet.

The Unity package under `Packages/com.mathemonster.multiplayer-core` contains only shared protocol contracts. Unity imports it as an embedded package automatically. The server compiles those exact same source files, so the wire-format definitions are not duplicated.

## Current prototype limitations

- Match state is in memory and is lost when the server stops.
- A match supports two connected players.
- Authentication, invitations, matchmaking, reconnection, persistence, rate limiting, TLS, and production hosting are not implemented.
- The server uses a small demonstration board with three sample balls.
- Gameplay commands are deliberately minimal; real MatheMonster commands must be designed from the existing game model before integration.

Do not expose this prototype server directly to the public internet.