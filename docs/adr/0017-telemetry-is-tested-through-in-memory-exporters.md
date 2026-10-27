# ADR-0017: Telemetry is tested through in-memory exporters

## Status

Accepted.

## Context

ADR-0016 has the API send traces, metrics and logs over OTLP. What those carry
is behaviour that matters: a trace has to say which User a request served and
contain its catalogue call, and nothing that leaves for Grafana Cloud may carry
a token, a Clerk ID, an email or what a reviewer wrote. None of it is visible
in an HTTP response, so ADR-0004's one seam cannot see it, and ADR-0004 says a
new seam needs its own ADR.

Two smaller questions came with it. The runtime traces and meters an outbound
call only from inside `SocketsHttpHandler`, so ADR-0009's stubbed
`HttpMessageHandler`, installed in its place, leaves no catalogue span. And
whether the exporters send anything, and where, is a question about a real
connection.

## Decision

**The test host swaps OTLP for in-memory exporters.** `AmbrosiaApiFactory`
adds `CapturedSpans`, `CapturedLogs` and `CapturedMetrics` to the app's own
providers. Instrumentation, filters, resource and the tags the app adds are
all the app's; only where the data goes is replaced. A test drives the app
over HTTP, as ADR-0004 requires, and asserts on what would have left the
process. Instrumentation listens process-wide, so a test sends its own
`traceparent` and looks only at its own trace.

**The catalogue stays a stub, under a real socket handler.** A test that needs
the catalogue's call traced gives the factory a `StubTransport` as
`catalogueWire`. The real catalogue client runs, through a real
`SocketsHttpHandler` whose connections are in-memory pipes to that stub
(`InMemoryWire`). Nothing is dialled, so ADR-0009's guarantee holds. This
widens ADR-0009's stubbed-transport seam to telemetry tests only: what the
catalogue does with an answer is still asserted in its own tests, not here.

**Exporting is tested against a loopback listener.** Whether an endpoint
switches the exporters on, and that nothing is sent without one, is asserted
against `LoopbackServer`, a stand-in Collector on 127.0.0.1, and against the
default OTLP ports staying silent.

## Consequences

- What leaves the process is under test without a Collector or Grafana in the
  suite. Whether the Collector and Grafana accept it is `scripts/test-stack.sh`'s
  job, against the real stack.
- The exporters are the only part of telemetry not exercised in-process. The
  loopback tests cover their switch, not their wire format.
- `InMemoryWire` speaks only as much HTTP/1.1 as the catalogue clients send:
  request heads and Content-Length bodies, over plain HTTP. A test that needs
  more should reconsider before extending it.
