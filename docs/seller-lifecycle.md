# Seller profiles and listing lifecycle

## Buying and selling with one account

A user may browse the public catalogue without signing in. The same signed-in user can contact other sellers and create a seller profile; the seller profile is separate from authentication and does not change the user's login role. Each user has at most one seller profile.

- Private seller (API kind `0`): use a display name and city. Private contact details are not part of the public seller response.
- Dealership (API kind `1`): supply business name, location and contact details, then create as many individual listings as needed. Selecting dealership does not grant verified status or moderation permissions.
- CarShop models a listing for **one specific vehicle**. Cars sharing a make and model may differ by VIN, mileage, history, photographs, price and equipment. A dealership keeps selling the other cars after one sells; only that particular listing leaves the public inventory. Do not model a batch as many copies in an individual used-car listing. Dealership data imports and multi-user business accounts can be added later without adding checkout.

Existing profiles default to private when the migration adds the kind. A later account-management feature may let sellers reclassify their profile with review where appropriate. There is no separate contract or checkout workflow: deals are arranged with the seller, and the seller marks a vehicle sold after concluding the sale.

## Server transitions and access

1. An authenticated user creates a seller profile with `POST /seller/private` or `POST /seller` (kind `1` for a dealership; address required).
2. The seller creates a vehicle record and a listing with photos. The vehicle belongs to that seller, and a vehicle can only be associated with one listing. The seller cannot attach another profile’s vehicle. The listing starts as Draft with no moderation status (pending).
3. An authenticated moderator configured by user ID can open `GET /api/listing/moderation/queue`. Use `Moderation__UserIds__0`, `Moderation__UserIds__1`, etc. on the backend, then restart. There is no moderator table and no public moderator enrolment.
4. `PUT /api/listing/{id}/approve` publishes a pending draft; `PUT /api/listing/{id}/reject` keeps that draft private and marks it rejected. When the seller actually changes the description or city, the listing returns to pending for review. A decision does not change an already reviewed or sold listing.
5. The owner calls `PUT /api/listing/{id}/sold` once the vehicle is sold. Published status is required. The catalogue excludes sold listings; the record and chat history are not deleted. An existing public detail link can show that the offer is no longer available. A private draft is visible by its full link only to its owner or a moderator. Hard deletion is only for a draft without conversation messages.
6. Catalogue/API consumers should use published listings for new offers, including recommendations. The seller dashboard includes the owner's drafts, active listings and sold items.

The ownership migration backfills from existing listings only. Legacy vehicle rows that were never linked to a listing remain unowned and cannot be attached to a user's new listing. The old direct vehicle update, delete and reserve HTTP actions are not exposed; sellers manage availability and changes through their listing.

Current moderation handles approval and rejection only. For a production rollout, suggested next steps are a reviewer audit log and a rejection reason, verified dealership documentation, and a way to manage paused or withdrawn offers without losing conversation history.
