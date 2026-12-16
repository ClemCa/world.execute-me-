# world.execute(me);

`world.execute(me);` is a general-purpose language for describing facts, deriving evidence, and trying changes. It is inspired by Mili's song of the same name.

Programs use declarations and rules to establish what is known, effects to change the live world, and timelines to explore consequences.

The language doesn't know anything about the world by default, this allows for high flexibility on modeling different domains and scenarios. You can determine whether a voting rule treats voters and candidates equally, which vertices in a graph can reach each other, or whether a thought implies the existence of a thinker.

```world

world lamp_and_listener:
    entity i:
        is lamp
        has light

    entity you:
        input presence: present | gone

    relation delivered(sender, listener)
    relation received_light(listener)

    rule receipt_of(sender, listener):
        delivered(sender, listener) => received_light(listener)

    theorem delivery_establishes_receipt(sender, listener):
        given delivered(sender, listener)
        prove received_light(listener)

    action send_light(sender, listener):
        sender give listener carrying light
        add delivered(sender, listener)
        emit light_sent(sender, listener)

// Rehearse with a present listener, even if the caller hasn't seen one.
suppose you.presence is present:
    send_light(i, you)
    assert(received_light(you) and you has light)

// The lamp still has its light in the live world.
assert(i has light)
when can(send_light(i, you)):
    send_light(i, you)
    assert(received_light(you) and you has light)
```

This repository contains:

- A [.NET 10 compiler](compiler/) named `wec`
- A [VS Code extension](extension/) with syntax highlighting and editor tools
- A [Docusaurus documentation site](website/)
- A [full song-inspired program](main.world)
- Small [example programs](examples/)

## Docs

A live version of the documentation is available at [https://world.clemcastuff.com](https://world.clemcastuff.com). You can also build the docs locally with:

```bash
cd website
npm ci
npm start
```

## License

[GLWTS Public License](LICENSE)
