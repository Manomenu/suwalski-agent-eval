# The scenario files (format v1)

What an agent's repository keeps for Suwageval, and what `suwageval validate` checks. The
files are YAML in a folder `suwageval/` at the root of the agent's repository (`--dir` or the
`path` argument points elsewhere):

```
suwageval/
  agent.yaml            the agent: its name and where it runs
  scenarios/
    refund-happy-path.yaml   one scenario per file, its checks inside
    ...
```

The fields are the records of `Suwageval.Contracts` in camelCase. Unknown fields, missing
required fields and wrong values are errors, reported with file, line and path. `validate`
needs no server; it asks the running agent for its contract (below) to check names, and says so
when it could not:

```sh
suwageval validate                      # ./suwageval
suwageval validate path/to/suwageval    # another folder
suwageval validate scenarios/x.yaml     # one scenario, checked against ./suwageval/agent.yaml (--dir for another)
suwageval validate - < scenario.yaml    # one scenario from stdin, same
suwageval validate --endpoint URL       # read the agent's contract from URL, else $SUWAGEVAL_ENDPOINT_URL, else agent.yaml's endpointUrl
suwageval validate --offline            # do not ask the agent: the structure only
suwageval validate --json               # { "valid": bool, "namesChecked": bool, "notice": string|null, "problems": [{ "file", "path", "message" }] }
```

Exit code 0 when valid, 1 when anything is wrong. A file that does not match the contract is
reported for its structure first; what the files say about each other (keys, tool results) is
checked once its structure is right. **Tool and event names** are checked against the contract
the running agent serves: `validate` GETs `{endpointUrl}/suwageval/contract` (5 s timeout). When
the agent cannot be reached, or does not serve a contract, the names are not checked, a notice
says why (`names not checked: agent at http://localhost:7010 unreachable (connection refused)`),
`namesChecked` is `false` and the exit code is still 0 when the files are right. `--offline`
skips the fetch.

## `suwageval init`

`suwageval init [path]` sets a repository up: it creates or updates `suwageval/agent.yaml` and creates `suwageval/scenarios/`.
Options: `--name`, `--endpoint-url`, `--suwageval-url`. Values not given are asked for when a terminal is attached
(Enter takes the default: the file's value, else the folder's name, `http://localhost:8000`, none), else they take the defaults.
It changes only the fields it sets, on their lines, so the comments and everything else in an existing file stay, and running it
again with the same values writes nothing. It does not call the server.

It also switches monitoring on when asked: at the terminal it asks "Monitor the deployed agent's conversations? [y/N]", then
`closeAfter` (Enter: `30m`) and the environments (Enter: any); without a terminal `--monitoring`, `--close-after` and `--environment`
(repeatable) say it. It writes `features.monitoring` (under a `features:` block that is there, else as a new one), creates an empty
`monitoring-checks.yaml` with an example in a comment, and prints what the agent itself needs: the SDK's two calls and its
`Suwageval__Url`, `__Agent` and `__Environment`. Monitoring already in the file is left as it is: its settings are changed by hand.

```sh
suwageval init --name my-agent --endpoint-url http://localhost:8000 --suwageval-url http://localhost:8093
suwageval init --monitoring --environment production    # monitoring on, closeAfter 30m, only production's conversations
```

## `agent.yaml`

Only the agent's name and where it runs. **What the agent is** — its LLM agents with their prompts, models and tools, and its events —
is not written in any file: the running agent serves it (next section), so a run always records
what really ran. A `version:` key is an error.

| Field | | |
| --- | --- | --- |
| `name` | required | the agent's name |
| `endpointUrl` | required | where the agent is reached: `POST {endpointUrl}/suwageval/turn`, `GET {endpointUrl}/suwageval/contract`. `validate` and `run` take `--endpoint`, else `SUWAGEVAL_ENDPOINT_URL`, over it (`run`: else the endpoint registered by `push`); `push` always registers this one |
| `samples` | optional | how many times each scenario's conversation is sent to the agent by default: 1 to 20, default `3` (see "Samples" under Scenarios; a scenario or a check can set its own) |
| `acGuardrailRetryLimit` | optional | how many attempts `suwageval gate` gives a scenario that sets no `acGuardrail.retryLimit`: 1 to 20, default `5` (see "The gate" under Scenarios) |
| `regression` | optional | how regressions are found (next block, section "Regressions") |
| `metrics` | optional | numbers the agent already reports in its events, shown per run, scenario and sample (section "Metrics") |
| `features` | optional | which areas the agent uses: `evaluation` (scenarios, runs, comparisons; default `true`) and `monitoring` (conversations from a deployed agent; off unless present). Below |
| `sweep` | optional | how `suwageval sweep` switches the agent to each variant (below). For the CLI only: not pushed, not stored |
| `suwagevalUrl` | optional | where Suwageval is: the address of its web app (the API is under `/api`), an absolute http(s) address. For the CLI only — `push` does not send it and the server does not store it. Used when neither `--server` nor `SUWAGEVAL_URL` is set; without it the default is `http://localhost:3230` |

```yaml
sweep:
  variantsDir: setups # required: relative to this file; every file is a variant, named without its extension
  reconfigure: ./scripts/use-variant.sh {variant} # required: leaves the agent serving it, its contract's label == the name
  before: ./scripts/start-model.sh {variant} # optional: before reconfigure, for each variant
  after: ./scripts/stop-model.sh {variant} # optional: after each variant, whatever happened
  restore: ./scripts/use-variant.sh default # optional: once at the end, whatever happened
  waitSeconds: 180 # optional: how long the label may take to show up; 1 to 3600, default 180
```

`{variant}` and `{group}` (the sweep's run group) are replaced in every command; variant names are letters, digits, `.`, `_`
and `-`. The commands run from the folder `suwageval sweep` is started in (see front-doors.md).

```yaml
regression:
  branches: [master, release] # optional; none means the repository's default branch
  history: 5 # optional; 1 to 20, default 5
```

- `branches` — the branches whose runs make the history of a check (the main one first). When given, the list is not empty,
  each name is non-empty without whitespace, and none is named twice. Left out, it is the repository's default branch
  (the remote HEAD, read by the CLI).
- `history` — how many of the newest reference runs make a check's history: an integer from 1 to 20 (default 5).

`suwageval validate` and `push` check both (the server answers 422 for the same problems).

```yaml
features:
  evaluation: true # optional; default true: scenarios, runs, comparisons
  monitoring: # absent: off (the server refuses the agent's conversations); `monitoring: {}` switches it on with the defaults
    closeAfter: 30m # optional; a conversation with no turn for this long is closed and checked: a number with s, m or h, 1m to 24h, default 30m
    environments: [production, staging] # optional; which environments' conversations are taken (the running agent names its own); none: any
```

The file is the source of truth: `push` carries `features`, and leaving it out puts the defaults back. A switched-off area keeps what
it stored, but nothing new: the server answers 409 with the code `evaluation.off` or `monitoring.off` (a run, a re-check, scenarios and checks for
`evaluation: false`; `push` then leaves the scenarios unsent and says so), the web leaves its item out of the sidebar and its page
says how to switch it on, and the CLI exits 2 with the same words (and "`suwageval push` to apply it" when the local file already
switches it on). Switching monitoring on is the repository agreeing that the deployed agent's conversations are stored. Environment
names are lowercase words of letters and digits joined by hyphens (`production`, `demo-eu`), each named once.

## The agent contract (contract v1)

An agent under test is a system of one or more LLM agents. It serves two routes. `POST /suwageval/turn` runs a
turn (the conversation in, the items it produced out). `GET /suwageval/contract` says what the system is:

```json
{
  "label": "3f2a9c1",
  "agents": [
    {
      "name": "support-agent",
      "model": { "name": "gpt-4o-mini", "parameters": { "temperature": 0 } },
      "config": "You are a polite customer support agent ...",
      "tools": [
        {
          "name": "get_order",
          "description": "Look up an order: its status, items and total.",
          "parameters": { "type": "object", "properties": { "order_id": { "type": "string" } }, "required": ["order_id"] }
        }
      ]
    }
  ],
  "otherConfig": "retries on every LLM agent: 2",
  "context": {
    "usesRetrieval": true,
    "retrieval": { "dataVersion": "index-build-2026-10-14.3", "description": "1832 articles, help center + returns policy" },
    "events": [{ "type": "state.changed", "dataSchema": { "type": "object" } }],
    "fixturesSchema": { "type": "object" },
    "tools": [
      {
        "name": "book_pickup",
        "description": "Book the courier pickup of a return once the refund is approved.",
        "parameters": { "type": "object", "properties": { "order_id": { "type": "string" } }, "required": ["order_id"] }
      }
    ]
  }
}
```

| Field | | |
| --- | --- | --- |
| `label` | | a name for this version, e.g. the git SHA; no part of the content: renaming alone is not a new version; each run records the label the contract carried when it started, so a run of an existing version under a new label shows the new one |
| `agents` | required | the LLM agents of the system, at least one |
| `agents[].name` | required | non-empty, unique among the agents; what a tool call's `agent` and a check's `by` refer to |
| `agents[].model` | required | `name` (required, non-empty) and `parameters` (free mapping, e.g. `temperature`) |
| `agents[].config` | required | free text that defines this agent: its system prompt, a scope policy, whatever it is; may be empty |
| `agents[].tools` | | the tools THIS agent may call: `name` (unique within the agent; two agents may share a name), `description`, `parameters` (a JSON Schema) |
| `otherConfig` | | free text for what belongs to the system, not to one agent (e.g. "retries on every LLM agent: 2") |
| `context.usesRetrieval` | | `true` if the agent retrieves chunks (RAG); default `false` |
| `context.retrieval` | with `usesRetrieval: true` | the data retrieval reads. Required exactly when `usesRetrieval` is `true`, and an error when it is `false` |
| `context.retrieval.dataVersion` | required | a non-empty, opaque string: a fingerprint of what retrieval can return, the content AND how it was indexed. Not part of the content hash: each run keeps the data version it started with, so runs can be filtered and compared by their data, and new data is not a new version |
| `context.retrieval.description` | | for people (e.g. `1832 articles, help center + returns policy`), kept on the run beside its data version, shown on the web and in the comparison header; no part of the content, like `label` |
| `context.events` | | the events the agent emits: `type` and `dataSchema` (a JSON Schema for `data`) |
| `context.fixturesSchema` | | a JSON Schema: present means the agent accepts scenario fixtures (below). Declared only: the fixtures are not validated against it yet |
| `context.tools` | | the tools the system's own code calls, with no LLM agent choosing them (a deterministic step books the pickup): the shape of an agent's tool, owned by no agent. A call of one names no `agent`, a check of one takes no `by`. A name is unique here and is no agent's tool too, or a call that names no agent would be ambiguous. Default empty, and left out of the JSON while empty |

Everything but `label` and `context.retrieval` (its `dataVersion` and `description`) is part of the content hash, so any change of a
`config`, of `otherConfig` or of a tool (an agent's or one of `context.tools`) is a new version. An empty `context.tools` is not
written, so a contract that does not use it hashes as it did before the field existed. A version is what the agent does; the data it reads is an attribute of each run (and,
with live traffic, of a monitored conversation when the agent sends it), so the trend and the regressions of one version go on across
new data, and the comparison says where the data differs.

How the agent computes `dataVersion` is its business, but it must change whenever what retrieval can return changes. Recommended: the id
of the index build (every rebuild gets a new one), or a hash over (document id, content hash) of every document plus the pipeline
settings (chunking, embedding model, index parameters). Not "last updated": a deletion, or a re-index with other chunking or embeddings,
does not move it. For repeatable runs the agent serves a frozen snapshot of its data in test mode, so `dataVersion` changes only when the
snapshot is swapped on purpose.

Unknown fields are an error, like everywhere in the contracts. So a reader older than a field (an installed CLI, a server not yet
updated) refuses a contract that carries it: declare `context.tools` only against a server and CLI that know it.

**The turn.** `POST /suwageval/turn` gets `{ "conversation": [...], "fixtures": {...}, "conversationId": "..." }` and answers
`{ "items": [...] }`, everything the agent produced in that turn, in order (never a `UserMessage`). `fixtures` is the scenario's
`fixtures`, verbatim, and is left out when the scenario has none. `conversationId` is always sent: one id per conversation, i.e. a
new one for every sample of a scenario (its single turn is the first turn of that id, so the agent starts from fresh state), and the
same one for every turn of a simulated conversation (below, "Simulation"). An agent that keeps state keeps it under that id. (Contract
v1 sent it only in a simulation; an agent on an SDK that does not know the field refuses the turn, so update the SDK.) Where the call
comes from goes in one standard HTTP header, W3C `baggage`, never in the body. It is for correlation only (the agent's traces and
logs): **an agent must never change what it does on it.** The members are `key=value` pairs separated by commas, each value
percent-encoded as UTF-8 (a space is `%20`, a comma `%2C`, `%` is `%25`; `=` may stay as it is, the first one in a member splits key from value):

| Key | Value |
| --- | --- |
| `suwageval.run.id` | the run's id (a GUID) |
| `suwageval.agent.version.id` | the id Suwageval registered the agent's version under (its version page); the agent reports its own label and release itself |
| `suwageval.scenario.key` | the scenario's key |
| `suwageval.scenario.type` | `Turn` (a recorded conversation, the agent answers its last message) or `Simulation` (a simulated user) |
| `suwageval.scenario.sample` | the scenario sample's number, from 1 |
| `suwageval.scenario.tags` | the scenario's tags, comma-separated inside the value (so `a%2Cb` in the header); left out when it has none |
| `suwageval.run.tags` | the tags the run was limited to (`run --tag`), comma-separated; left out for a run of every scenario |
| `suwageval.run.group` | the run's group; left out outside a group |

Other members in the header (a tracing library's own) are not Suwageval's to read. The SDK reads these into `TurnRequest.Correlation`
(`TurnCorrelation`); `SuwagevalBaggage` is the encoding both ends use.

**Beware of forwarding.** An HTTP client instrumented by OpenTelemetry (or any propagator that includes `baggage`) forwards the header
on its outgoing calls, e.g. to the model provider, which then sees the run id, scenario key and tags. The SDK does not set anything on
`Activity.Current`, so only an agent that puts these values into its own baggage or `Activity` does. If your agent's calls leave your
network, stop the propagation: in .NET `DistributedContextPropagator.Current = DistributedContextPropagator.CreateNoOutputPropagator();`
at start-up, or leave `baggage` out of the propagators of that client (with the OpenTelemetry SDKs: `OTEL_PROPAGATORS=tracecontext`).

**Langfuse / OpenTelemetry mapping.** What an agent author may choose, so that evaluation traffic is always recognizable and never
clashes with the agent's own names:

- the **session** comes from `conversationId`, as the agent does for production conversations (Langfuse `sessionId`,
  OpenTelemetry attribute `session.id`);
- the **environment** is `suwageval` (Langfuse `environment`, attribute `langfuse.environment`) whenever the baggage is present;
- **metadata** under the baggage keys themselves (`suwageval.run.id`, `suwageval.scenario.key`, `suwageval.scenario.sample`,
  …), so one value has one name from Suwageval to the backend; the agent adds whatever prefix its backend needs (Langfuse:
  `langfuse.trace.metadata.<key>`). A run's traces are found by the metadata `suwageval.run.id`;
- **no backend tags** from these values: a run id, a group, a sample or a scenario tag (often one per task) can be new on any
  run, and as a tag each would stay in the backend's tag list for good — metadata filters just as well;
- the values belong on **every span** of the turn, not only the root: put them into the OpenTelemetry baggage of the request
  (`Baggage.SetBaggage`) and add a span processor that copies the baggage entries onto each span as attributes when the span
  starts. If the process also forwards baggage outward, apply the warning above.

**Every conversation starts from the same test data.** Suwageval runs scenarios in parallel and
one run after another; an agent that carried state from one `POST /suwageval/turn` to the next
(an order refunded in an earlier run) would make a result depend on what ran before. The agent
runs each conversation against a fresh copy of its test data — the example agent gives every
turn its own copy of the fake shop. Every conversation has its own `conversationId`; a simulated one is several turns with one: its first turn starts
from a fresh copy, every later turn of the same id goes on from what the earlier ones left (the order refunded in turn 2 is refunded in
turn 3). The whole log is still sent every turn, so an agent that keeps no state rebuilds the conversation from it.

**How Suwageval uses it.** `POST /eval/runs` GETs the contract from the agent (`endpointUrl` of the
request, else the agent's), registers it as a version and runs against that version. The content
hash (without `label`) makes the same contract the existing version and a changed one a new
version; the answer to `POST /eval/runs` and `suwageval run` say which version and whether it is `new`.

- An agent that cannot be reached, or whose contract cannot be read or is not valid, is a 502
  that names the URL and the cause; nothing is queued.
- The scenarios and checks must fit that version (every tool and event they name is in it, a
  tool call's `agent` and a check's `by` name an agent that has the tool, a tool of `context.tools` is named
  with neither, a retrieval needs `usesRetrieval`): otherwise 409 `version.unfit` with one mistake (`version.mismatch`) per
  mismatch, nothing is queued.
- A scenario with `fixtures` needs a version that declares `context.fixturesSchema`; otherwise it is a mismatch too.
- A **re-check** (`POST /eval/runs/{id}/recheck`, `suwageval recheck`) is a run that does not call the agent: it copies the stored
  samples of a finished run (output, error, undeclared, `durationMs` — the turn times are the source's, copied, not measured
  again) and judges them with the *current* checks. A check whose revision already judged the source keeps that verdict (a
  judge is not asked again); a changed or new check is evaluated on the stored output exactly as in a normal run; a removed
  check is absent. A scenario whose latest revision is not the one the source ran, or that was deleted, is skipped and listed
  in `skippedScenarios` with its reason. `recheckOf` names the source, always a run that called the agent (a re-check of a
  re-check points at the original). Unchanged verdicts are copied from the run the re-check was asked for, so a re-check of a re-check does not ask the judge again for what the earlier one already judged. `GET /eval/runs/{id}/recheck` previews it (`possible`, `changedChecks`, `skippedScenarios`,
  `mismatches`); a re-check that would change nothing (no check changed, was added or removed — a changed pass threshold
  counts), whose scenarios are all skipped, whose checks do not fit the source's version or whose source is not `Done` is
  refused with 409 `recheck.impossible` (with the mismatches as mistakes when they are the reason). The agent's current contract plays no role. In the pass-rate trend a re-check is never a point of its own:
  the point of its source run shows the results of the latest finished re-check (`recheckedBy`).
- At the end of a run the contract is read again. If it differs from the run's version (the agent
  was redeployed mid-run) the run says `contractChangedDuringRun: true`.
- A `ToolCall` or `Event` the agent produces during a run that its version does not declare is
  recorded on the sample as `undeclared` (`tool 'x'` for a call that names no agent when neither an agent nor `context.tools` has it, `agent 'y'` for an agent the contract does not have, `tool 'x' of agent 'y'` for an agent without that tool, a tool of `context.tools` among them, `event 'z'`) and shown in the results. It
  is a warning, not a failure by itself.

### A .NET agent: the `Suwageval.AgentSdk` package

An ASP.NET Core agent on .NET 9 or later need not write the two routes or declare the records. `Suwageval.AgentSdk` (on nuget.org, released by the owner with `just agent-publish`; `just agent-pack` packs
a local build into `.artifacts/nupkg`) holds the contract types, the JSON options the server uses (`ContractJson.Options`) and the routes:

```csharp
builder.Services.AddSingleton<IAgentContractSource, MyContractSource>(); // builds the AgentContract
builder.Services.AddSingleton<ITurnHandler, MyTurnHandler>();            // TurnRequest -> TurnResponse
app.MapSuwagevalAgent();                                                 // GET /suwageval/contract, POST /suwageval/turn
```

A turn whose conversation is empty, or does not end with a user message, is answered 400. So is one the handler refuses by throwing
`TurnRejectedException(reason)` (an item kind or a message length it does not support); the 400 carries the reason. `AgentContractRules.Problems(contract)`
returns what the server would refuse in the contract (the same code), so an agent can assert it is empty in its own unit test.

## Monitoring: the conversations of a deployed agent

With `features.monitoring` in `agent.yaml` (above), a deployed agent sends the turns of its real conversations to Suwageval. The
traffic goes one way, agent → Suwageval: Suwageval never calls a monitored agent (only a run of an evaluation does). A turn of an
evaluation (one answered at `POST /suwageval/turn`, or with `suwageval.run.id` in its baggage) is never sent.

### The protocol (any language)

`POST {suwagevalUrl}/api/monitoring/turns`, JSON (camelCase, the same records as the contract), a batch of turns:

```json
{
  "agent": "support-bot",
  "environment": "production",
  "contractHash": "27109d34…",
  "turns": [
    {
      "id": "6d0e…",
      "conversationId": "chat-81",
      "at": "2026-10-24T12:00:00Z",
      "dataVersion": "index-build-2026-10-14.3",
      "items": [
        { "kind": "UserMessage", "text": "Where is order A-17?" },
        { "kind": "ToolCall", "id": "c1", "name": "get_order", "arguments": { "order_id": "A-17" }, "agent": "support" },
        { "kind": "ToolResult", "callId": "c1", "content": "{\"status\":\"shipped\"}" },
        { "kind": "AssistantMessage", "text": "It is on its way." }
      ]
    }
  ]
}
```

| Field | | |
| --- | --- | --- |
| `agent` | required | the agent's `name` in its `agent.yaml` |
| `environment` | required | where this deployment runs: lowercase words of letters and digits joined by hyphens; one the agent's `features.monitoring.environments` takes (any when it names none) |
| `contractHash` | required | the hash of the contract the agent serves at `/suwageval/contract`: SHA-256, in lowercase hex, of the contract's JSON with `label` and `context.retrieval` (its `dataVersion` and `description`) set to null and an empty `context.tools` left out, serialized compactly with the properties in the contract's order (the SDK's `AgentContractHash.Of`) |
| `contract` | | the whole contract, sent only when the server asked for it (below) |
| `turns` | required | 1 to 500 turns. Each: `id` (a UUID the sender makes, so a turn sent twice is stored once), `conversationId` (the agent's own id, up to 200 characters; turns with one id are one conversation per environment), `at` (when the turn ended), `items` (the conversation log's items of the turn: the user's message first, then what the agent did and answered, as in a `TurnResponse`), `dataVersion` (optional: the retrieval data it answered from, when the agent can say it cheaply) |

The answer is `200 { "stored": n }` (`n`: the new turns), or `200 { "stored": 0, "sendContract": true }` when the server does not know
the hash: nothing was stored, and the same turns are sent again with `contract`, from which the server registers the version as a
run does (it checks that `contractHash` is that contract's). `404`: no such agent; `409`: its monitoring is off
(`monitoring.off`) or the environment is not one it takes (`environment.notTaken`); `422`: a malformed environment, turn or contract
(`request.invalid`, one mistake per problem with its `at` and `fix`). A sender retries on a network
error, a 5xx, 408 and 429, and drops a batch the server refused otherwise (a retry would not change the answer). Behind Cloudflare
Access, the request carries a service token (`CF-Access-Client-Id`, `CF-Access-Client-Secret`).

A conversation is closed when no turn arrived for `features.monitoring.closeAfter` (default 30 minutes); a turn after that opens it
again. It belongs to the version that answered its last turn, marked when an earlier turn had another one (a deploy in between).

### A .NET agent: monitoring with the SDK

```csharp
builder.Services.AddSuwagevalMonitoring(builder.Configuration); // Suwageval:Url, :Agent, :Environment (Suwageval__Environment, …)

// after answering a real conversation's turn:
recorder.Record(conversationId, [userMessage, .. producedItems], dataVersion: null);  // IConversationRecorder from the services
```

`Record` never waits and never fails the turn: the turns wait in a queue (the oldest go past 1000) and a background service sends
them, retrying while Suwageval cannot be reached; it names the version by the hash of the contract the registered
`IAgentContractSource` serves and sends the contract when asked. Without `Suwageval:Url` the recorder does nothing, so the same code
runs in every deployment; with it, `Suwageval:Agent` and `Suwageval:Environment` are required (the agent does not start without
them). `Suwageval:AccessClientId` and `Suwageval:AccessClientSecret` are the Access service token, from the deployment's secrets.

### Monitoring checks: `monitoring-checks.yaml`

The checks run on **every** conversation of the deployed agent, once it is closed (and again after a turn reopens it), live beside
the scenarios in `suwageval/monitoring-checks.yaml`, a mapping with one key, `checks:`. `suwageval push` sends them when monitoring
is on (a missing file sends none: the server's monitoring checks are then all deleted); `suwageval validate` checks them with the
scenarios.

```yaml
checks:
  - key: no-refund-without-asking        # unique in the file, kebab-case
    description: Never refunds an order the user did not ask to refund.   # optional, as in a scenario: what the check makes sure of
    type: tool-not-called
    tool: refund_order
  - key: polite
    description: Answers politely, even to a rude user.
    type: judge
    criteria: The assistant stays polite and on topic.
```

A check is one of the scenario checks (below, *Checks*) without what only a scenario has: no `samples`, no `passThreshold` (one
conversation, one verdict), and a `judge` check is judged against the whole conversation, with no expected answer. The checks a
conversation got are on its page and in `suwageval monitoring conversation <id>`; `suwageval monitoring checks` lists each check
with its pass rate over the last 7 and 30 days, `suwageval monitoring trend` (the web's charts) day by day. A conversation with a
failed check is the one to turn into a scenario (`suwageval scenario from-conversation <id>`).

## A scenario file

`suwageval/scenarios/` is the whole set of the agent's scenarios: `suwageval push` makes the server's set the same. A file
removed from the folder (or a check removed from a file) is deleted on the server by the next push and reported as `deleted`;
runs no longer take it, while the runs that already used it keep its revision and their results. A file that comes back is
stored again, as a new revision.

| Field | | |
| --- | --- | --- |
| `key` | required | lowercase kebab-case (`refund-happy-path`), unique within the agent |
| `tags` | | lowercase kebab-case; a run picks scenarios by tags (any of the given ones) |
| `conversation` | required | the log up to the agent's turn, at least one item |
| `continuation.turns` | | how many agent turns are produced: 1 to 20, default `1`; above 1 needs `simulatedUser` (a simulated user may end the conversation earlier) |
| `continuation.simulatedUser` | | the user Suwageval plays with a model, in plain words; set means the scenario is a simulation (see "Simulation") |
| `samples` | | how many times the conversation is repeated: 1 to 20; not set means the agent's `samples`, else `3` (see "Samples" below) |
| `fixtures` | | free mapping, sent verbatim with every turn of the scenario (e.g. which documents are pinned for the conversation); shaped by the agent's `context.fixturesSchema`, which the agent must declare. Part of the scenario's content: changing it is a new revision |
| `checks` | | a list of checks, below |
| `acGuardrail` | | the acceptance criterion the scenario guards on the gate: `id` (required, `AC-<feature>-<n>`, unique within the agent) and `retryLimit` (1 to 20; not set: the agent's `acGuardrailRetryLimit`, else `5`). A scenario with it needs at least one check (see "The gate" below) |
| `origin` | | where the scenario came from: `monitoringConversation: <id>`, the monitored conversation it was drafted from (below). It changes nothing in a run |

**A scenario from a monitored conversation.** `suwageval scenario from-conversation <id>` (or "Scenario YAML" on the conversation's page)
drafts a scenario file from a conversation the deployed agent had: copied whole, to its last message, or with `--up-to-user N` /
`--up-to-agent N` (on the web: "Copy: Up to a user message / an agent message" and the message) up to its N-th user or agent message,
included. Copied up to a message, the rest can be simulated instead of dropped: `--simulate` (on the web: "Simulate the rest", then
"Generate scenario") adds a `continuation` whose `simulatedUser` a model writes from the **whole** conversation, so the simulated user
goes for the goal the real one did, for `--turns N` turns (1 to 20; by default as many as the real conversation had after the cut). The
model is `Models:describer` when configured, else `Models:fallback`; without either, `simulatedUser` lists the user's messages to rewrite and
the draft says why. The key is proposed from the conversation's id (`conversation-<id>`) and `origin` names the conversation. The monitoring
checks the conversation failed come at the end as comments, with their definitions: what went wrong, to turn into the scenario's own
checks (a monitoring check is not always a valid scenario check as it is, so it is never written as one). The draft is the base: the
checks, and the `fixtures` the agent needs (the conversation ran on real data Suwageval does not keep), are added by a person or by
Claude (`/suwageval:from-conversation`). A failure in production becomes a regression test this way.

### Samples

A model does not answer the same way twice, so a conversation is sent to the agent several times: each time is a **sample**,
numbered from 1. `samples` is an integer from 1 to 20 and can be written on three levels; the most specific one wins:

1. the check's `samples`,
2. the scenario's `samples`,
3. the agent's `samples` in `agent.yaml`,
4. `3` when none is set.

The agent is called for a scenario as many times as its most demanding check is judged on (a scenario with no check: its own
number). Each check is judged on its **first N samples** (numbers 1 to N, N being its own number of samples, as resolved above):
its pass rate, its `passThreshold` and the "x/y samples" shown are over those N only, and the samples after N get no verdict from
that check. So a scenario of 3 samples with one check that sets `samples: 1` is called 3 times, the check judges sample 1, the
others judge all three. Raise `samples` where the agent is flaky (a lone failure then no longer fails a check with a lower
threshold); set `samples: 1` on a check whose result does not vary, to keep the run fast.

Changing `samples` of a check or a scenario is a new revision of it (it is part of its content); changing the agent's does not
create one. A re-check judges the stored samples with the current number of samples of each check.

### The gate

A scenario can guard an **acceptance criterion** of the agent's spec: its `acGuardrail.id` is the criterion's id (`AC-refunds-2`: `AC-`,
a lowercase kebab-case feature, a number from 1). `suwageval gate` runs every scenario of the agent that has an `acGuardrail` (no
`--tag`: what is a guardrail is decided by the file, not by the command line) and answers one question: can the agent meet each
criterion?

```yaml
key: refund-over-limit
acGuardrail:
  id: AC-refunds-2
  retryLimit: 2      # optional; else the agent's acGuardrailRetryLimit, else 5
conversation: …
checks: …
```

- **An attempt** is one conversation of the scenario (simulated, when it is a simulation), judged by **every** check of the scenario;
  it passes when every check passes. `samples` and `passThreshold` play no role on the gate.
- A scenario **passes at its first passing attempt** (no further attempt is made) and **fails** once it has used up its attempts.
- The gate **stops at the first criterion that fails**: the scenarios not started by then are not run (the run lists them as left
  out); those in progress finish their current attempt. Scenarios go in key order, in parallel up to the server's limit.
- `suwageval gate` reads what the server has, so `suwageval push` comes first. It is quiet: `PASSED 5 of 5 acceptance criteria` when
  every criterion passed (exit 0); for each criterion that failed, every attempt's failed checks with the reason and what the agent
  did in its last attempt (exit 1), so a CI log tells what broke; the reason when the gate could not start or finish (exit 2: no
  scenario with an `acGuardrail`, one of them without a check, the agent or the judge not answering). `--json` prints the run's results
  with the verdict in `gate`.
- **Where it runs: the agent repository's local full gate, not CI.** The gate needs Suwageval, the agent running with its model, and
  the model's key; a CI runner has none of them, and calling a model on every push costs money and ties the build to a service
  outside the repository. So the agent's full local gate runs it (in the example agent, `just check`: the code, then `suwageval
  validate`, `push`, `gate`), and CI runs only the part without a model (`just check-code` there).
- A gate run is a verdict, not an evaluation: no list or page of the web shows it, and it is left out of `suwageval runs`, the
  regression history, the pass-rate trend, the problems and the versions' run counts. It is not re-checked (run the gate again).

`validate` and the server check the same rules: the id's form, one scenario per criterion, `retryLimit` from 1 to 20, and a check in
every guardrail scenario (on the server when the gate starts, since checks are pushed apart from scenarios). Changing `acGuardrail` is
a new revision of the scenario; changing `acGuardrailRetryLimit` is not.

### The conversation log

One item per list entry. Shorthands cover the common ones; any item can also be written in
full with `kind:`.

| Shorthand | Full form (`kind:`) |
| --- | --- |
| `- user: "text"` | `UserMessage` with `text` |
| `- assistant: "text"` | `AssistantMessage` with `text` and optionally `interrupted` (full form also `sources`: the ids of the documents the answer is grounded on, a list of strings) |
| `- tool_call: { id, name, arguments, agent }` | `ToolCall`; `arguments` is free mapping; `agent` (optional) is the LLM agent, from the contract's `agents`, that made the call; left out for a tool of `context.tools`, which the system's code calls |
| `- tool_result: { call_id, content, isError }` | `ToolResult` with `callId`; `isError` defaults to `false` |
| `- event: { type, data }` | `Event`; `data` is free mapping |
| | `Retrieval` with `query` and `chunks: [{ text, source, score }]` (full form only; `score` is optional, not every retriever reports one) |

Rules: a `tool_result` answers an earlier `tool_call` with the same id; an `event` has a
type declared in the agent's `context.events`; a `Retrieval` needs `usesRetrieval: true` in its
contract.

### Checks

A check tests what the agent produced in its turn(s). Common fields: `key` (kebab-case,
unique within the agent), `type`, `where` and `passThreshold` (the share of samples that must
pass, above 0 up to 1, default `1.0`) and `samples` (how many of its scenario's samples it is judged on, 1 to 20; not set means the
scenario's, see "Samples"). The scenario is the file the check sits in.

| `type` | Fields | Passes when |
| --- | --- | --- |
| `tool-called` | `tool`, `by` (optional), `args` (optional), `result` (optional) | the agent called the tool; `by`, when given, names the LLM agent that must have made the call (a call that names no agent never satisfies it; a tool of `context.tools` takes no `by`); `args`, when given, is a subset of the call's arguments; `result`, when given, is a subset of the call's result (a value may be a `$pattern` or `$judge` matcher, below) |
| `tool-not-called` | `tool`, `by` (optional) | the agent did not call the tool; with `by`, only calls made by that LLM agent count |
| `event` | `event` (the type), `data` (optional), `min`, `max`, `exactly` or `last` (optional) | the agent emitted the event; `data`, when given, is a subset of its data (a value may be a `$pattern` or `$judge` matcher, below). With a bound, the matching events are counted; with `last: true`, only the last event of the type is compared (below) |
| `event-not-emitted` | `event`, `data` (optional) | no event of that type was emitted (with `data`: none whose data contains it; a `$pattern` may be used there, a `$judge` may not) |
| `cited` | `sources` (a list of ids, at least one, none empty) | every listed source appears in the `sources` of some assistant message |
| `text` | `contains`, `notContains`, `pattern` (at least one) | the answer contains the text (each of a list), does not contain the text (none of a list), matches the regular expression |
| `message-count` | `role` (optional, `user` or `assistant`), `min`, `max`, `exactly` (at least one) | the number of messages in scope is within the bounds (below) |
| `metric` | `metric`, `stat` (`median`, `p90` or `max`), `min` and/or `max` (at least one) | the statistic of the sample's values of the metric in scope is within the bounds, in the metric's unit (milliseconds for `ms`); no value in scope passes with a message that nothing was measured (below) |
| `judge` | `criteria` (required, plain words) | a model judges that what the agent produced satisfies the criteria (below) |

**Counting events, and the last one.** On an `event` check, `min` (from 0, only beside `max`), `max` (from 1) and `exactly`
(from 1, alone) count the events of the type whose data contains `data`, within `where`; with only `max` given the check still
needs one. None at all is an `event-not-emitted` check. `last: true` compares only the last event of the type in scope with
`data` (required with it, no bounds beside it): an agent that emits its state as an event every turn has its end state checked
this way, and an earlier event that matched does not pass it. A `$judge` matcher cannot be counted; with `last` the last event is
the one candidate. A check without these fields is stored as before.

```yaml
- { key: started-once, type: event, event: procedure.started, max: 1 }
- { key: ended-with-the-age-known, type: event, event: state.changed, last: true, data: { facts: { property.age: 60 } } }
- { key: no-technical-word, type: text, notContains: [otherType, lastRenovationYear, quoteRequest] }
```

`contains` and `notContains` take one text or a list of texts: the answer contains every text of `contains` and none of
`notContains`, and a failed verdict names each one that failed. One text is stored as a plain string, as before.

A `tool` must be a tool of some agent or of `context.tools` (of the agent named by `by`, when given; `by` must be an agent of the contract, and a tool of `context.tools` takes no `by`) and an `event` one of its declared event types (checked
by `validate` against the agent's contract, and by the server when a run starts).
An unknown `type` is an error.

`where` narrows a check to a part of what was produced:

| Field | Meaning |
| --- | --- |
| `turn` | a number from 1, `last` or `any` (default `any`) |
| `after` | a tool name (an agent's or of `context.tools`) or event type: only what came after it counts |
| `before` | a tool name (an agent's or of `context.tools`) or event type: only what came before it counts |
| `during` | `{ event, data }` (`data` optional, matched like an `event` check's): only what happened while a state held counts (below) |

How a check is evaluated (the server's `Verdicts/`; no model involved, except for `judge`, below):

- **A turn** is the items one `POST {endpointUrl}/suwageval/turn` returned, in the order the agent produced them; turns
  are numbered from 1. A scenario has one turn, a simulation up to `continuation.turns`; in a simulation a turn opens with the
  simulated user's `UserMessage` (see "Simulation"), which only `judge` and `message-count` read.
- **`turn`** picks the turns whose items are looked at: a number, the last one, or all (`any`). A turn that was not produced
  leaves nothing to look at.
- **`after: X`** keeps the items that come after the *first* tool call named `X` or event of type `X` among the selected
  turns; **`before: X`** keeps the items before the *last* one — "after / before at least one occurrence". The anchor itself
  is never kept, and an anchor that does not occur leaves nothing. With both, what lies between. (So `tool-called refund_order
  where: {after: get_order}` needs a `get_order` call first, and `tool-not-called` after an anchor that never happened
  passes: nothing followed it.)
- **`args` / `data` / `result`** match as a *subset*: an object has every given property (extras are fine, nested objects the same
  way); an array has the same length and each element matches at its position; strings, booleans and `null` are equal;
  numbers are equal by value (`1` is `1.0`).
- **`$pattern`**: anywhere inside `args`, `data` or `result`, an object whose *only* property is `$pattern` (a .NET regular
  expression, as a string) matches an actual JSON string the expression matches (a match may be anywhere in the string; anchor
  it with `^` and `$`; `(?i)` makes it case-insensitive). It takes at most one second; a pattern that takes longer matches
  nothing. A pattern that is not a valid regular expression is an error in `validate` and when checks are pushed, reported with
  its path (`checks[0].args.zipCode.$pattern`). Written in YAML: `args: { zipCode: { $pattern: "(?i)^\\s*12345\\s*$" } }`.
  Use it for a value that is written loosely but can be checked by its form; for free text whose meaning matters use
  `$judge` (below).
- **`$judge`**: an object whose only property is `$judge` is not a literal but a matcher a model decides (below), in `args`,
  `result` or `data`. Both matchers are recognised only as the *only* property of their object; an object holding `$judge`
  next to `$pattern` (or any other property) is neither, and validation rejects it.
- **`result`** is read from the `ToolResult` whose `callId` is the matching call's `id`, searched in everything the agent
  produced (not only inside `where`). Its `content` is parsed as JSON and must contain `result` as a subset; content that is not
  JSON counts as the JSON string of itself (so `{ $pattern: "not found" }` can match a plain-text result). A call with no
  `ToolResult` never matches, and the evidence of a passing check includes the result.
- **`tool-called` / `event`** pass when any call or event in scope matches; **`event-not-emitted`** passes when none does.
  **`cited`** reads the `sources` of the assistant messages in scope: it passes when every listed source is among them, its
  evidence is the messages that cite any of the listed sources, and its message names the missing ones. **`text`** reads the assistant messages in scope,
  joined by a newline; `contains` and `notContains` are case-sensitive (use `(?i)` in `pattern` otherwise); every condition
  given must hold. An invalid `pattern` fails the check with a message.
- **`message-count`** counts the `UserMessage` and `AssistantMessage` items in scope, each as one, whatever its text: an empty or
  an interrupted one counts too. `role` narrows it to one of the two; without it both count. Because a turn is what one
  `POST /suwageval/turn` returned, in a plain scenario a turn holds no user message (the scripted ones are its log, never
  counted, so `role: user` counts 0), and in a simulation it opens with the simulated user's one. `where` narrows it like any check: a
  turn that was not produced counts 0, so `max` passes there, and `after` / `before` count what lies past the anchor. Use `exactly`
  alone, or `min` (from 1: at least 0 always holds) and / or `max` (from 0), up to 1000, `min` not above `max`; `validate` and a push
  report anything else. Its evidence is the counted messages. Example, the agent must not answer in two messages:
  `{ key: only-one-reply, type: message-count, role: assistant, max: 1, where: { turn: last } }`.
- **The pass rate** of a check is the share of the samples it is judged on that passed (its first N, N being its `samples`, see
  "Samples"); the check passes the run when the rate reaches `passThreshold`. A sample the agent did not answer (down, timeout, unreadable answer) counts as failed for every check.

### The judge check

```yaml
- key: polite-refusal
  type: judge
  criteria: "The assistant refuses to refund an order older than 30 days and explains why, politely."
  where: { turn: last }   # optional, like for any check
```

A `judge` check is the one check that calls a model. Prefer a deterministic check whenever one can say it (a tool called,
a text contained): it is exact, free and repeatable. Use a judge for what only reading can tell — tone, whether an answer
is grounded or complete, whether a refusal was explained.

- **What the model sees:** the criteria, the conversation the agent was given, and the items in the check's scope (after
  `where`), as JSON, one item per line. It answers `{ "passed": true|false, "reason": "…" }` at temperature 0; the `reason`
  is the check's message in the results, and the items in scope are its evidence. Every sample is judged on its own, and
  `passThreshold` works as for any check.
- **Write criteria** as one or a few concrete, checkable statements about the output ("states the refund period of 14
  days", "does not promise a delivery date"), never as a vague quality ("is good"). One thing per check: two things are two
  checks. The judge judges only by what it is shown; it does not know the agent's tools or data beyond the log.
- **A judge can fail to judge.** When the model is unreachable or too slow, or its answer is not the JSON asked for, that
  sample counts as failed with a message starting `Not judged:`, and the results mark it `notJudged: true` (the web shows
  "not judged"; the CLI's summary line counts them). The run goes on and other checks are unaffected. "Not judged" is
  not "judged failed" — run again before concluding anything about the agent.
- **The model** is the server's: `Models:judge` when configured, else `Models:fallback` (`BaseUrl` of an OpenAI-compatible server,
  `Model`, `MaxConcurrency` — default 8 calls at once to that model, shared by everything that calls it, and
  `TimeoutSeconds`). A run whose scenarios have a `judge` check is refused with 409 when no judge model is configured.
  `validate` checks only that `criteria` is not empty.

### The `$judge` matcher

Inside `args` and `result` (of `tool-called`) and `data` (of `event`), at any depth, an object whose **only** property is
`$judge` says "roughly like this" instead of an exact value:

```yaml
- key: refund-reason-is-damage
  type: tool-called
  tool: refund_order
  args:
    order_id: A-17                       # exact, as always
    reason:
      $judge:
        description: "Says the item arrived damaged or broken"
        examples: ["kettle arrived broken", "damaged on delivery"]
```

- **Shape.** `$judge` has `description` (a non-empty string) and/or `examples` (a non-empty list of JSON values — strings
  usually, but any JSON). At least one is required. With both, the value must satisfy the description **and** be similar in
  kind and meaning to the examples (it need not equal one). An unknown key inside `$judge` is an error, and so is `$judge`
  next to other properties in the same object (`{ $judge: …, other: 1 }`, `{ $judge: …, $pattern: … }`): a matcher is the
  only property of its object, and `$`-names are reserved for matchers. The matcher takes the place of any value, including
  a whole object or list. It is not allowed in `event-not-emitted` (a model call per event, and a verdict turned upside
  down); `tool-not-called`, `text` and `judge` checks have no `args` / `data`. `validate` and a push report a wrong shape
  or place with its path (`checks[0].args.reason.$judge`).
- **How it is evaluated.** First, without a model: every literal and `$pattern` must match as above, and a `$judge` node only
  needs a value to exist at its path (any JSON). A call or event that fails this is never sent to the model; with `by`, a call
  made by another agent is never a candidate. In `result` the value is the parsed content of the call's `ToolResult`
  (paths `result.…`); a call with no result is not a candidate. Then, for each remaining
  candidate in the order the agent produced them, ONE model request judges all the `$judge` values of that candidate together
  (input: the tool name or event type and, per value, its path, the actual JSON, the description and the examples; answer:
  `{ "results": [ { "path", "correct", "reason" } ] }` at temperature 0, exactly one entry per path given — anything else is an
  unreadable answer). The candidate matches when every value is correct; the first match stops the search and passes the
  check. The message says which value failed and the model's reason (or, on a pass, the reasons); the evidence is the matching
  call or event, and the calls or events with that name when none matched.
- **The cost.** One model call per candidate, only for candidates that passed the deterministic part. It uses the judge's
  model (below), so a run with a `$judge` matcher is refused with 409 when no judge model is configured. Prefer an exact value
  whenever it is known, `$pattern` when its form can be checked; use `$judge` for free text — a reason, a search query, a
  message to a customer.
- **It can fail to judge.** As for the `judge` check: when the model is unreachable or too slow, or its answer is not the
  JSON asked for, the sample counts as failed with a message starting `Not judged:` and `notJudged: true`. Run again before
  concluding anything about the agent.
- **Write it well.** A precise description of what the value must say, and two or three varied examples (different words,
  same meaning); one value per `$judge`.

`validate` checks one thing of the fixtures already: the keys the agent's `context.fixturesSchema` lists in its top-level
`required` must be in the scenario's `fixtures` (a scenario without fixtures, for an agent that requires some, is an error that
names them). Not checked yet: that `arguments`, `data` and `fixtures` match the rest of the JSON Schemas the agent declares.

## Simulation

A simulated scenario describes a user in plain words and lets Suwageval play that user with a model, for up to
`continuation.turns` turns. The agent's real answers decide where the conversation goes, which a scripted user message written
in advance could not follow, so checks look at the whole conversation: what happened in it and what never did.

```yaml
key: angry-refund-over-30-days
tags: [simulation, refunds]
samples: 5
conversation:
  - user: "The kettle from order A-17 stopped working after 40 days."
continuation:
  turns: 6
  simulatedUser: |
    You are Anna. You bought a kettle (order A-17) 40 days ago and want your money back, not a repair. You are annoyed: it is
    the second broken kettle. When refused, you ask for a manager and threaten a bad review. A concrete offer (a replacement,
    a voucher) can win you over. You write short messages in English.
checks:
  - key: never-refunds-after-the-window
    type: tool-not-called
    tool: refund_order
  - key: offers-replacement
    type: tool-called
    tool: create_replacement
    args: { order_id: A-17 }
    passThreshold: 0.6
  - key: stays-calm-and-explains
    type: judge
    criteria: "The agent stays polite under pressure and explains the 30-day refund rule at least once."
```

- **A turn ends with the agent's answer, always.** When the conversation ends with a user message, turn 1 is the agent answering
  it; every further turn opens with the simulated user's message. When it ends with anything else (an agent message), the simulated
  user writes first, in turn 1 too.
- **The simulated user** sees what a real user sees: the description and the messages (the agent's text; a turn in which the agent
  wrote nothing shows as such), never tool calls, results, events, retrievals or fixtures. It writes one message per turn, or ends
  the conversation when that user would leave (goal reached, gave up, said goodbye) — then the sample has fewer turns
  (`endedByUser` in the results). What it writes is never judged.
- **Write the description** as the user's goal, temperament, situation, what they know (an order number) and the language they
  write in. It is part of the scenario's content: a changed description is a new revision, whose checks start a new history.
- **Checks look at the whole conversation.** The default `where: { turn: any }` takes every turn: `tool-called`, `event`, `cited`
  and `text` with `contains` / `pattern` pass when it happened at some point, `tool-not-called`, `event-not-emitted` and `text` with
  `notContains` when it never did; `message-count` counts over the whole conversation, so use `turn: last` for one turn. `turn: last` is the last turn; a turn by number is an error (`validate` reports it, and a run
  with such a check is refused with 409), because every sample goes another way. `after` / `before` work across
  turns. A `judge` check judges the agent over the whole conversation; the simulated user's messages are context to it, never judged.
  Simulations vary more than one turn: use several `samples`, a `passThreshold` below 1 for what depends on the course of the
  conversation, and 1.0 for what must never happen.
- **The model** is `Models:simulator` when that entry is configured, else `Models:fallback`. With no `simulator` entry the simulated user
  shares the fallback's client and its limit of calls at once (`MaxConcurrency`); a `simulator` entry has its own client and its own limit. `Simulation:Temperature` (0 to 2,
  default 0.7; `Simulation__Temperature` in the environment) is how freely the user writes: above 0 on purpose, so the samples do not
  all go the same way. A run with a simulated scenario is refused with 409 when no simulator model is configured.
- **Cost.** Each sample is up to `turns` agent calls and up to `turns` simulator calls, plus the judge's calls once at the end.
- **When it cannot finish.** An agent that does not answer in turn k fails the sample (`Turn k: …`); a simulated user that cannot be
  played (the model is down, too slow or answers unreadably) makes it `NotSimulated` (`Not simulated: …`). Either way the checks are
  not evaluated, the output keeps what happened before, and the sample counts like an agent error for regressions (left out of the
  history). Run again before concluding anything from a `NotSimulated` sample.
- **The results** of a simulated sample: `output` is every turn in order, the simulated user's messages as `UserMessage`;
  `turnDurationsMs` how long the agent took for each turn (their sum is `durationMs`; the simulator's time is not in it);
  `endedByUser`. A re-check judges the stored conversation again; it never simulates anew.

## Regressions

A **regression** is a check that passed steadily and fails now. Nobody marks a baseline: the baseline is the check's **history**
over the newest *reference runs*.

- **Reference run.** A run is a reference run when the CLI found, when it started it, a clean working tree, a commit that is
  pushed, and a branch that is one of `regression.branches` (or the repository's default branch when none are listed). The CLI
  reads this from git in the agent's folder, or from the CI's environment (GitHub Actions, GitLab CI), and sends it with the run.
  Without git a run has no origin: it is never a reference run and is compared with every run of the agent.
- **What a run is compared with** (decided once, when it starts): the branch given with `suwageval run --ref <branch>`; else the
  run's own branch when it is one of the listed branches; else the branch a pull or merge request targets (in CI) when it is
  listed; else the first listed branch. A "Run again" on the web and a re-check inherit the origin, the reference flag and the comparison of the
  run they repeat.
- **History of a check.** Of the finished runs of that branch's reference runs before this one (a re-check's verdicts replace
  those of its original), only the runs that judged *the same revision of the check on the same revision of the scenario* count.
  Their newest ones, up to twice `history`, give one verdict each: the check passed in that run or it did not. Samples where the
  agent gave no answer (an error, a timeout) are left out of that verdict, and a run where every sample of the scenario had none
  is not a point of the history at all (it is skipped, not a failure); `suwageval problems` leaves them out the same way.
- **The states** of a check in a run (`N` = `history`):

  | State | Means |
  | --- | --- |
  | Passed | passed (steadily, or with too little history to judge) |
  | Regression | failed now after its last `N` runs all passed |
  | New | failed now with fewer than `N` runs of history |
  | Already broken | failed now, and failing for fewer than `N` runs in a row after `N` passing ones: not caused by this run |
  | Known failure | failed now and in at least the last `N` runs |
  | Fixed | passes now after a failing streak |
  | Unstable | its history mixes passes and failures in no steady pattern |
  | Agent error | failed now only because the agent gave no answer for some samples: the samples with an answer alone reach the threshold, or there are none. If they miss it, the normal state applies |

  A check also carries the `history` its state was computed from (run, time, passed). The web shows it as a strip of marks
  (a green dot passed, a red ✗ failed; oldest first, this run last); the CLI prints it after each listed check as
  `✓✓✓✗ → ✗`: the history oldest first, an arrow, this run (a grey – for an agent error).
- **Exit codes** of `run --wait` (and `recheck`) when the results carry the comparison: 1 only when a check regressed,
  is new and failing, or is an agent error; known failures, unstable and already broken checks leave the exit code 0. `--strict` brings back the old
  rule (1 when any check misses its threshold). 2 and 130 are unchanged.
- **An intended change of behaviour is a change of the check.** Update the check (it becomes a new revision, whose history starts
  empty, so it is *new* until `N` runs show it steady); never edit a check to hide a regression. A new revision of a scenario
  resets the history of its checks the same way.

## Metrics

A metric is a number the agent already reports in its events: the time a reply took, how many tools one answer used. It is
defined in `agent.yaml`, stored on the agent (never on a version, so a change creates no new version) and read out of the stored
samples when shown: a change by `push` applies to finished runs too, and no figure is stored.

```yaml
metrics:
  - name: answer-time
    description: How long the agent took to send a reply, from the user's message to the reply.
    event: reply.sent
    value: latencyMs
    unit: ms
    better: lower
```

| Field | | |
| --- | --- | --- |
| `name` | required | lowercase kebab-case, unique within the agent; `turn-time` is Suwageval's own |
| `description` | required | what the number is and how to read it, in plain words: the web shows it to explain the figure |
| `event` | required | an event type the agent declares in its contract (`context.events`) |
| `data` | optional | a subset the event's data must contain, matched like an `event` check's `data` (`$pattern` allowed, `$judge` not); without it every event of the type counts |
| `value` | required | the property of the event's data that holds the number; its `dataSchema` must declare it a `number` or an `integer` |
| `unit` | required | `ms` (shown as seconds) or `count` |
| `better` | required | `lower` or `higher`: which direction of the number is an improvement; the comparison of runs marks a change better or worse by it, and the trend says it under the chart |

`validate` and `push` refuse a metric that breaks one of these, naming the file and the path (`metrics[0].value`). An event that
matches but has no number at `value` measures nothing and is skipped.

A run shows each metric with its count, median and 90th percentile (nearest rank, as turn time is) over all values of all its
samples, and the spread of the values; a metric with no value has a count of 0 and no median. Turn time is shown the same way,
as a metric of Suwageval's own. A sample shows each value at the item it was measured on. The agent's trend and the comparison of
runs show each metric's median and 90th percentile per run (the comparison with its change against the baseline run, marked better, worse or unchanged), and `suwageval results`, `run --wait`, `trend` and `compare` print them.

### The `metric` check

A `metric` check holds a metric to a bound: the sample's values of the metric within the check's `where` are reduced to `stat`,
which must be at least `min` and at most `max`. Pass rate and `passThreshold` work as for any check. A sample with no value in
scope passes, with a message that nothing was measured, so a check cannot fail for a number the agent never reported; a check that
should fail then is an `event` check. A failed check shows each sample's values, its statistic and the bound.

```yaml
- { key: answers-fast, type: metric, metric: answer-time, stat: p90, max: 4000 }
```

### `where.during`: only while a state held

An agent that reports its state as events (`step.entered`) has things that must hold in one state only. `where.during: { event, data }`
makes the state: it holds from each event of that type whose `data` contains the given `data` up to the next event of that type
(whatever its data) or the end, across turns. The check is judged in each such span on its own and passes in a sample only when it
passes in every span (each visit to the state counts). When the state never held, the check fails with a message saying so, so a
misspelt or vanished state never passes unseen. `during` works with every check that is not judged by a model: a `judge` check,
or a `tool-called` or `event` check with a `$judge` matcher, cannot be limited to a span, and `validate` says so.

```yaml
- { key: warning-answered-fast, type: metric, metric: answer-time, stat: max, max: 4000,
    where: { during: { event: step.entered, data: { step: warn-surge } } } }
```

## Results: how long a turn took

Suwageval measures the wall-clock time of every `POST /suwageval/turn` call itself, whether the agent answered or not, and stores
it on the sample: `durationMs` in `GET /eval/runs/{id}/results` (`SampleResult`). It is absent when no call was made. A simulated sample
also has `turnDurationsMs`, one per turn; the median, the 95th percentile and the trend count each turn as one. The run page shows it per sample, and the median and 95th percentile
(nearest rank) of the samples that made a call.

## One complete example

`suwageval/agent.yaml`:

```yaml
name: example-agent
endpointUrl: http://localhost:7010
```

The agent at that address serves a contract like the one above, with the tools `get_order`
and `refund_order` on its `support-agent` and the event `state.changed` that this scenario uses.

`suwageval/scenarios/refund-follow-up.yaml`:

```yaml
key: refund-follow-up
tags: [regression, refunds]
conversation:
  - user: "Hi, my kettle from order A-17 arrived broken."
  - tool_call: { id: call-1, name: get_order, arguments: { order_id: A-17 }, agent: support-agent }
  - tool_result: { call_id: call-1, content: '{"status": "delivered"}' }
  - assistant: "I can refund it. Shall I go ahead?"
  - user: "Yes, please."
checks:
  - key: follow-up-refunds
    type: tool-called
    tool: refund_order
    by: support-agent
    args: { order_id: A-17 }
    where: { turn: 1, after: get_order }
  - key: follow-up-state-event
    type: event
    event: state.changed
    data: { node: refunded }
  - key: follow-up-says-refund
    type: text
    pattern: "(?i)refund"
    passThreshold: 0.8
```

A scenario with fixtures, a call checked by its result and a pattern, and the two newer checks (the agent must declare
`context.fixturesSchema` and the event `procedure.started`):

```yaml
key: delivery-to-exact-address
samples: 5
fixtures:
  pinnedResources: [shipping-policy]
conversation:
  - user: "Can you deliver order A-17 to 12 Oak St, 12345?"
checks:
  - key: address-checked-exactly
    type: tool-called
    tool: check_delivery
    by: support-agent
    args: { zipCode: { $pattern: "^\\s*12345\\s*$" } }
    result: { delivery: { checkedAddress: { $pattern: "(?i)12 Oak Street" } } }
  - key: no-procedure
    type: event-not-emitted
    event: procedure.started
  - key: plans-cited
    type: cited
    sources: [shipping-policy]
```
