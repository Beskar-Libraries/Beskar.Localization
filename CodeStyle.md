# C# Code Style & Architecture Guidelines

This document defines the mandatory coding style, performance, and architecture guidelines for the `Beskar.Localization` repository.

## File & Type Organization
* **Strictly One Type Per File**: Never declare more than one top-level type (`class`, `struct`, `record`, `record struct`, `interface`, `enum`, or `delegate`) in a single `.cs` file. Small spec models, records, attributes, exceptions, and enums must each reside in their own dedicated file.
* **File Naming**: Every `.cs` file must match the name of the type it declares. Partial types split by responsibility must use `<TypeName>.<Responsibility>.cs`.
* **File-Scoped Namespaces & Clean `using` Directives**: Always use file-scoped namespaces (for example, `namespace Beskar.Localization.Plurals;`). Never inline long namespace prefixes on type names; import namespaces with `using` directives instead.

## Indentation & Spacing
* **3-Space Indentation**: Always use exactly **3 spaces** for indentation across C# files and generated source output. Never use tabs or 4 spaces.
* **Line Endings**: Use LF (`\n`), UTF-8 without BOM, no trailing whitespace, and a final trailing newline (as enforced by `.editorconfig`).
* **Clean Vertical Spacing & Logical Blocks (No Code Blobs)**: Separate distinct conceptual sections (guards, setup, processing phases, control-flow blocks, cleanup, and returns) with a single blank line; never use consecutive blank lines.

## Code Clarity & C# Language Features
* **Sharp XML Comments**: Document public APIs with concise, focused XML comments. Use single-line `<summary>` tags for members and multi-line `<summary>` blocks for top-level types.
* **Implicit Typing (`var`)**: Prefer `var` for local variable declarations whenever the type is clear.
* **Explicit `public` in Interfaces**: Always write an explicit `public` access modifier on every interface member.
* **Extension Blocks (`extension(...)`)**: Always declare extension methods and properties using C# 14 `extension(...)` blocks.
* **Explicit Culture / `IFormatProvider`**: Always pass `CultureInfo.InvariantCulture` or an explicit `IFormatProvider` to parsing and formatting APIs; never rely on ambient thread culture.
* **Collection Expressions**: Prefer C# collection expressions (`[1, 2, 3]`, `[]`) over array allocations.
* **Explicit `// ignored` in Empty `catch` Blocks**: Never leave intentionally empty non-test `catch` blocks blank; always include `// ignored`.
* **Security First**: Validate untrusted BCP-47 tags, headers, cookies, and routes against CR/LF and control-character injection, bound cache and input sizes, and fail closed.

## Performance & Span-First Design
* **Prefer Span-Based Operations**: Default to `Span<T>`, `ReadOnlySpan<T>`, `IBufferWriter<char>`, and `IBufferWriter<byte>` for parsing, negotiation, formatting, and escaping.
* **Stack & Pooled Buffers**: Use `stackalloc` for small bounded scratch buffers and `Beskar.Memory` pooled buffers (`ObjectPool<T>`, `SpanOwner<T>`, `BufferWriter<T>`) for reusable allocations.
* **Zero Reflection & NativeAOT Ready**: Keep runtime and generated hot paths reflection-free, trim-safe, and allocation-free.

## Custom Roslyn Source Generators
* **Target `netstandard2.0` with `PolySharp` and a Dedicated `netstandard2.0` Helper Layer**: Keep `Beskar.Localization.Generator` self-contained with zero unpackaged runtime DLL dependencies, strictly immutable value-equatable pipeline specs (`SequenceArray<T>`), independent per-AdditionalFile parsing, and mandatory incremental cacheability tests.
* **Isolate Internal-Only Source Generators from NuGet Consumers**: Always reference `Beskar.Memory.Code.EnumGenerator` with `PrivateAssets="analyzers;build;buildTransitive"`.

## Testing Guidelines
* **Framework**: Use `TUnit` on `Microsoft.Testing.Platform`.
* **Deterministic Tests**: Tests must be 100% deterministic with zero wall-clock sleeps.
* **No Underscores in Test Names**: Test method names must use PascalCase with no underscores (`_`).
* **Zero Comments in Tests**: Test files must not contain any inline, block, or XML comments.
