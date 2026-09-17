# Internal portal

The Internal Host serves the independent reviewer workspace at `/internal`.
The portal is a small static client: all business data comes from the
authenticated Internal API, which calls the Website public API through the
typed HTTPS integration boundary where needed. It does not import Website
entities, migrations, or connection strings.

The first slice covers submission lists, content/service visibility, and chat
conversation/message flows. Chat uses `/hubs/chat` for post-commit refresh
notifications and REST for durable history. The separate authentication layer
owns the browser session/token transport; the portal must send authenticated
requests and never invent backend actor fields.

Set `Chat:Attachments:RootPath` to an absolute private directory to enable the
filesystem attachment adapter. Without it, attachment upload/download remains
fail-closed. Production Entra, managed identity, Blob/Defender, and email
values are deployment configuration and are not committed to this repository.
