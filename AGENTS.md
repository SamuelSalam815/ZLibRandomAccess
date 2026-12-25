# Agent guidance

## Working style

- Make small, focused changes that are easy to review. Respect the user's existing simplifications and requested scope.
- Use precise names that distinguish input from output, available from consumed bytes, and completion from disposal.
- Prefer straightforward code with minimal nesting; use early returns where appropriate without changing cleanup behavior.

## Stream pumps

- Follow `ARCHITECTURE.md`: extract pump decisions into independently testable logic and keep stream code as the imperative shell for I/O and state updates.
- Keep loop-continuation decisions together in the logic, rather than scattering them through the stream. When practical, call the decision directly in the loop condition.
- Let the logic throw for error conditions instead of returning an instruction to throw. Avoid decision types or output parameters that duplicate values the pump already calculates.
- Keep related operations together and in a clear order: place adjacent `fixed` statements consecutively, update the remaining input count after inflate, then derive consumed bytes from the before/after counts.

## Tests

- Name tests `<MethodName>_<Observable>_<Condition>`, for example `ShouldContinue_Throws_WhenInflateMakesNoProgress`.
- Test distinct observable behaviors and edge cases directly; remove redundant tests when a decision method is replaced or cases cover the same behavior.