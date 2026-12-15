# Deployment

Database: no migration.

1. **MySQL installations:** add `EntityIds:Key` to the API's deployed `appsettings.json`: a random text of at least
   32 characters. Every API instance needs the same value. Keep it with the other secrets: changing it changes every
   address and signs everybody out. MongoDB and Cosmos DB installations need nothing.
2. **Deploy the Authentication service and the API together.** A preview process started before the update holds a
   token that is not marked as background; its preview is refused and lost. Let the queues drain first if that matters.
3. **MySQL installations: flush the Redis keys of the Authentication service** (or the whole Redis, which holds only
   caches and sessions), so old refresh records cannot renew a session. With in-memory caching a restart does this.
4. Everybody signs in again. Old addresses with numbers no longer open a chat.

**Rollback:** deploy the previous version. Sessions issued by the new one hold GUIDs, which the old version cannot
read with MySQL, so flush Redis again.
