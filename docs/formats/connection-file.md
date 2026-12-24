# The connection file

`econ serve <scenario>` builds the scenario's world as `econ run` does and then hosts it for control clients
instead of running its ticks. It leaves the run folder a run leaves (the run report's format) and, while it
is serving, one file more: `control.json`, which says where that world can be reached and with what token.

```json
{
  "formatVersion": 1,
  "runId": "20261215-140322-9f3ac1",
  "endpoint": "pipe://economicon-20261215-140322-9f3ac1-Qk7mZ2vA",
  "token": "9Hk2mQ7tZ1xV4bN8cR0pS6wY3dL5fJ7gA2eU9iO1kT4"
}
```

| Field | What it is |
|-------|------------|
| `formatVersion` | The version of this format. 1 today; raised when the shape of the file changes. |
| `runId` | The run folder's own ID, so a client that was handed the file alone still knows which run it names. |
| `endpoint` | Where to connect: `pipe://<name>` for a named pipe on Windows, `tcp://127.0.0.1:<port>` for a loopback socket elsewhere. The name or port is this serve's own, so two serves on one machine never share one, even where their run folders are named alike: the pipe name is the run's name and then 8 base64url characters of this serve's, and the port is whichever the operating system gave. A client reads the address out of this file; it never builds one from the run id. |
| `token` | This run's token, which every request must carry in its `Token` header. 32 random bytes written as 43 base64url characters, made afresh for every serve. |

## What it means that the file is there

The serve writes the file as it starts listening and deletes it as it stops, so a run folder holding one is a
world being served now. A serve killed outright leaves the file behind; a client that cannot connect to the
address in it has found such a folder, and the world it named is gone.

On Windows a client opens the file sharing its deletion (`FILE_SHARE_DELETE` beside read and write), so that
the serve can withdraw it in the middle of a read: Windows refuses to unlink a file a reader holds any other
way, and a client that blocks the unlink is a client that leaves `control.json` in the folder of a run that
has ended. The read goes on returning the bytes it opened after the name is gone.

## Who can read it

The token in the file is what lets a client drive the world, so the file is written readable by nobody but
the user who started the serve: on Windows it allows that user's account alone, with the runs folder's
inherited permissions dropped, and elsewhere it is created with mode 600. The token never goes anywhere else
- not into the report, the log or the output of the verb.
