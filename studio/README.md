# Car Studio community board

`board.json` is read live by every copy of the Hoon Town Car Studio. It lists cars that players have finished
(`"waiting"`: done, waiting for the next game update) and cars that are in the game (`"ingame"`).

Only the host writes to it, from the Car Studio in host mode. Please don't edit it by hand.
