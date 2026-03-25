# Loop.Core.Cache

A generic, thread-safe in-memory cache for .NET 9 applications.
Evicts using LRU (Least Recently Used) ordering with built-in protection
against cache stampedes on hot keys.

## Requirements

- .NET 9
- No external dependencies beyond `Microsoft.Extensions.DependencyInjection.Abstractions`
