namespace SaigonBite.Core.Domain;

/// <summary>Role stored in the Users table (discriminator for the actor generalisation).</summary>
public enum UserRole { LocalCustomer, ForeignTourist, KitchenStaff, Shipper, Admin }

/// <summary>Customer sub-type used by the payment Strategy selection (BR13).</summary>
public enum CustomerType { Local, Tourist }

/// <summary>The 8 order states of section C. Delivered, Cancelled and Failed are terminal.</summary>
public enum OrderStatus { Placed, Confirmed, Preparing, Ready, OutForDelivery, Delivered, Cancelled, Failed }

/// <summary>Who performs a state transition (section C, "Allowed actor").</summary>
public enum ActorRole { Customer, KitchenStaff, Shipper, Admin, System }

public enum VoucherType { Percent, Fixed }

public enum PaymentStatus { Pending, Paid, Refunded, PartiallyRefunded, NotCollected, Failed }

public enum PaymentKind { Charge, Refund }
