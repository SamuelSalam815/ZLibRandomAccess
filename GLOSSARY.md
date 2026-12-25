# Glossary

- **Pump:** One iteration involving one call to zlib.
- **Pump loop:** A loop that repeats pumps as needed.
- **Pump decisions:** Choices about zlib arguments, buffer management, and whether to pump again.
- **Buffer-management decisions:** Choices about how buffers are used, distinct from performing those operations.
- **Produced output:** Bytes emitted by a pump, not necessarily everything zlib holds internally.

If a term is unclear or used inconsistently, ask for clarification early rather than assume its meaning.