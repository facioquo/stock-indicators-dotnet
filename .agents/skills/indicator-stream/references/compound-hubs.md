# Compound hubs

The inner hub is the compound hub's provider, so `ProviderCache` holds its results. Follow `StochRsiHub`; `GatorHub`, `StcHub`, and `EpmaHub` are the other examples. Base class choice follows the output, as for any hub.

## Constructors

Provide two `internal` constructors:

- The provider constructor builds the inner hub, delegates with `: this(...)`, and then calls `OwnProvider()`, so `Unsubscribe()` releases the inner hub instead of leaving it computing.
- The hub constructor passes the inner hub to `base` and validates. It never calls `OwnProvider()`, since the caller still holds that hub.

A factory that builds the inner hub outside a constructor marks the result the same way (`ToPvoHub` over bars). Validate in the factory too, so an invalid argument throws with nothing subscribed. Read the inner hub's parameters from it instead of taking them again.

## Extensions

Offer the standard chain-provider overload and one that accepts the inner hub, documented in `<remarks>` as non-standard chaining that reuses the hub.

## Rollback

The inner hub rolls itself back. Override `RollbackState` only for the compound hub's own state, replaying the inner results through the same update method `ToIndicator` calls.
