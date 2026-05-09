# Prompts

This folder holds every prompt the app sends to a model. Prompts are composed
from small Markdown files so they're easy to read, diff, and swap per model.

## Folder layout

```
Prompts/
└── <PersonaOrTask>/        e.g. Support, Triage, Summarizer
    ├── 01_role.md
    ├── 02_objective.md
    ├── 03_context.md
    ├── 04_tools.md
    ├── 05_guardrails.md
    ├── 06_output_format.md
    └── 04_tools.gpt-4.1-mini.md     (optional model override)
```

One folder per persona. Files inside are sections that get concatenated in
numeric order to form the final prompt.

## Section naming

`NN_section_name.md`

- `NN` - two-digit order prefix (`01`, `02`, ...). Required.
- `section_name` - lowercase, `snake_case`. Becomes the section tag in the
  final prompt: `04_tools.md` -> `<tools>...</tools>`.

Standard order (use these unless you have a reason not to):

| Order | Name             | Purpose                                    |
|-------|------------------|--------------------------------------------|
| 01    | role             | Who the model is.                          |
| 02    | objective        | What it must accomplish.                   |
| 03    | context          | Background facts, domain info.             |
| 04    | tools            | Available tools and when to use them.      |
| 05    | guardrails       | What it must / must not do.                |
| 06    | output_format    | Exact shape of the response.               |

Skip any section that doesn't apply - don't pad with empty files.

## Model-specific overrides

`NN_section_name.<model-id>.md` replaces the default for that model only.

```
04_tools.md                  <- default
04_tools.gpt-4.1-mini.md     <- used when model = gpt-4.1-mini
```

Rules:
- An override must have a matching default with the same `NN_section_name`.
  The loader throws on orphan overrides at startup (catches typos).
- Use overrides for **shortening** on smaller models (4.1-mini, 5.4-mini),
  not for changing meaning. If the instruction differs by model, that's a
  smell - re-think the prompt.

Supported model ids: `gpt-4.1`, `gpt-4.1-mini`, `gpt-5.4`, `gpt-5.4-mini`.

## Section delimiters

Default is XML-style tags:

```
<role>
You are a support agent for {product_name}.
</role>

<tools>
You can call: search, escalate.
</tools>
```

XML tags survive markdown, lists, and code blocks inside the section without
ambiguity. Opt out per-prompt in code (`SectionStyle.MarkdownHeader` or
`SectionStyle.None`) only when you have a reason.

Don't put the section header inside the `.md` file - the builder adds it.

## Variables

Use `{name}` for substitution. Pass values via `Build(model, variables)`.

```
<role>
You are a support agent for {product_name}. Today is {date}.
</role>
```

Rules (strict mode, always on):
- Every `{name}` in the prompt **must** be supplied in `variables`.
- Every key in `variables` **must** appear at least once in the prompt.
- Mismatch throws at `Build` time. Fail loud, not silent.
- Use `{{` for a literal `{`, `}}` for a literal `}`.

Variable names are `lower_snake_case`. Keep them short and obvious.

## Writing style

- **First line of the section sets the frame.** Don't bury the lede.
- **Imperatives, not descriptions.** "Reply in the user's language." beats
  "The assistant tries to reply in the user's language."
- **Positive over negative.** "Always cite a source." beats "Don't make
  things up."
- **One rule per line** in `guardrails` and `output_format`. Easier to diff,
  easier for the model to follow.
- **Don't repeat instructions across sections.** Pick the right home.
- **Keep `output_format` last and explicit.** If you want JSON, show the
  schema. If you want prose, say "no preamble, no closing pleasantries."

## When to add a new section

Don't, unless:
1. The content doesn't fit any of the six standard sections, **and**
2. You'll reference it by name from another section or from code.

Otherwise extend an existing section. More sections != better prompt.

## Reviewing prompt changes

Treat prompt edits like code:
- Diff the `.md` files in the PR.
- If you change a default, decide whether each model override still makes
  sense. Stale overrides are the most common bug.
- If output behavior is sensitive, add or update a snapshot test that
  builds the prompt for each `(persona, model)` pair.

## Adding a new persona

1. Create `Prompts/<NewPersona>/`.
2. Add the sections you actually need (start with `01_role`,
   `06_output_format`; add others as required).
3. Build it from code: `new Prompt("NewPersona").Build(Models.Gpt54);`
4. No registration step. The folder name *is* the registration.
