# Solution Structure

## Responsibilities
- Create the .NET solution and projects under `src-webapi`.
- Organize code by conventional project boundaries.
- Keep dependencies directed toward stable, reusable layers.
- Use the prefix `ProgramX.Platform` before project names.
- Separate projects according to role and technology, eg.
  | Role | Project suffix |
  |---|---|
  | Interfaces | `Contract` |
  | Models | `Model` |
  | Database | `Data` |
  | Web API | `Api` |
  | Tests | `Test` |
  This is not an exhaustive list.

## Constants

All text must be made into Constants.

