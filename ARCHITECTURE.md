# Architecture decisions

## Extract pump decisions

**Context:** Pump decisions should be easily testable as stream functionality grows.

**Decision:** Prefer always extracting pump decisions into independently testable logic.

**Alternative:** Extract only complex decisions or keep them inline; this reduces indirection but makes isolated testing less consistent.

**Consequence:** Even simple streams may need an additional logic layer.