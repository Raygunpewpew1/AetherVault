package com.aethervault.catalog.data

object SqlQueries {
    const val CreateCollectionTable = """
        CREATE TABLE IF NOT EXISTS my_collection (
            card_uuid TEXT PRIMARY KEY,
            quantity INTEGER DEFAULT 1,
            date_added DATETIME DEFAULT CURRENT_TIMESTAMP,
            card_data BLOB,
            sort_order INTEGER DEFAULT 0
        )
    """

    const val CreateDecksTable = """
        CREATE TABLE IF NOT EXISTS Decks (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            Name TEXT NOT NULL,
            Format TEXT NOT NULL,
            Description TEXT,
            CoverCardId TEXT,
            DateCreated DATETIME DEFAULT CURRENT_TIMESTAMP,
            DateModified DATETIME DEFAULT CURRENT_TIMESTAMP,
            CommanderId TEXT,
            CommanderName TEXT DEFAULT '',
            PartnerId TEXT,
            ColorIdentity TEXT,
            CommanderArchetype TEXT DEFAULT 'Unknown'
        )
    """

    const val CreateDeckCardsTable = """
        CREATE TABLE IF NOT EXISTS DeckCards (
            DeckId INTEGER,
            CardId TEXT,
            Quantity INTEGER DEFAULT 1,
            Section TEXT DEFAULT 'Main',
            DateAdded DATETIME DEFAULT CURRENT_TIMESTAMP,
            PRIMARY KEY (DeckId, CardId, Section),
            FOREIGN KEY (DeckId) REFERENCES Decks(Id) ON DELETE CASCADE
        )
    """

    const val CollectionTableInfo = "PRAGMA table_info(my_collection)"
    const val CollectionAddSortOrder = "ALTER TABLE my_collection ADD COLUMN sort_order INTEGER DEFAULT 0"
    const val CollectionSeedSortOrder = "UPDATE my_collection SET sort_order = rowid WHERE sort_order = 0"
    const val CollectionAddIsFoil = "ALTER TABLE my_collection ADD COLUMN is_foil INTEGER NOT NULL DEFAULT 0"
    const val CollectionAddIsEtched = "ALTER TABLE my_collection ADD COLUMN is_etched INTEGER NOT NULL DEFAULT 0"
    const val CollectionAddReferencePriceUsd = "ALTER TABLE my_collection ADD COLUMN reference_price_usd REAL"
    const val CollectionAddReferenceCapturedAt = "ALTER TABLE my_collection ADD COLUMN reference_captured_at TEXT"
    const val DecksTableInfo = "PRAGMA table_info(Decks)"
    const val DecksAddCommanderName = "ALTER TABLE Decks ADD COLUMN CommanderName TEXT DEFAULT ''"
    const val DecksAddCommanderArchetype = "ALTER TABLE Decks ADD COLUMN CommanderArchetype TEXT DEFAULT 'Unknown'"

    const val CreatePricesTable = """
        CREATE TABLE IF NOT EXISTS card_prices (
            uuid       TEXT NOT NULL,
            source     TEXT NOT NULL,
            provider   TEXT NOT NULL,
            price_type TEXT NOT NULL,
            finish     TEXT NOT NULL,
            currency   TEXT NOT NULL,
            price      REAL NOT NULL,
            PRIMARY KEY (uuid, source, provider, price_type, finish)
        )
    """
    const val CreatePricesIndex = "CREATE INDEX IF NOT EXISTS idx_prices_uuid ON card_prices(uuid)"
    const val CreatePricesUuidSourceIndex = "CREATE INDEX IF NOT EXISTS idx_prices_uuid_source ON card_prices(uuid, source)"
    const val PricesGetByUuid =
        "SELECT provider, price_type AS PriceType, finish, currency, price FROM card_prices WHERE uuid = @uuid AND source = 'paper'"
    const val PricesCount = "SELECT COUNT(*) FROM card_prices"
    const val PricesSyncFromAttached = """
        INSERT OR REPLACE INTO card_prices (uuid, source, provider, price_type, finish, currency, price)
        SELECT uuid, lower(source), lower(provider), lower(priceType), lower(finish), lower(currency), price
        FROM today.prices
        WHERE price IS NOT NULL AND price > 0
          AND lower(source) = 'paper'
          AND lower(provider) IN ('tcgplayer', 'cardmarket', 'cardkingdom', 'manapool')
          AND lower(priceType) = 'retail'
          AND lower(finish) IN ('normal', 'foil', 'etched')
    """

    const val SelectFullCard = """
        SELECT c.*, ci.scryfallId, s.name AS setName, s.keyruneCode,
            cl.alchemy, cl.brawl, cl.commander, cl.duel, cl.future, cl.gladiator, cl.historic,
            cl.legacy, cl.modern, cl.oathbreaker, cl.oldschool, cl.pauper, cl.paupercommander,
            cl.penny, cl.pioneer, cl.predh, cl.premodern, cl.standard, cl.standardbrawl, cl.timeless, cl.vintage,
            cp.cardKingdom, cp.cardKingdomFoil, cp.cardKingdomEtched, cp.cardmarket, cp.tcgplayer, cp.tcgplayerEtched
        FROM cards c
        LEFT JOIN cardIdentifiers ci ON c.uuid = ci.uuid
        LEFT JOIN sets s ON c.setCode = s.code
        LEFT JOIN cardLegalities cl ON c.uuid = cl.uuid
        LEFT JOIN cardPurchaseUrls cp ON c.uuid = cp.uuid
    """
    const val WhereUuidEquals = " WHERE c.uuid = @uuid"
    const val WhereNameAndSet = " WHERE c.name = @name AND c.setCode = @set LIMIT 1"
    const val WhereScryfallId = " WHERE c.scryfallId = @sid LIMIT 1"
    const val SelectScryfallId = "SELECT scryfallId FROM cardIdentifiers WHERE uuid = @uuid"
    const val SelectRulings = "SELECT date, text FROM cardRulings WHERE uuid = @uuid ORDER BY date"
    const val SelectOtherFaces = "SELECT otherFaceIds FROM cards WHERE uuid = @uuid"

    const val SelectImportLookupRowsCards = """
        SELECT c.uuid AS UUID, c.name AS Name, c.faceName AS FaceName, c.setCode AS SetCode, s.name AS SetName,
            c.number AS Number, ci.scryfallId AS ScryfallId, c.asciiName AS AsciiName,
            CASE
                WHEN COALESCE(c.isOnlineOnly, 0) = 1 OR COALESCE(c.isOversized, 0) = 1 THEN 6
                WHEN COALESCE(c.isFunny, 0) = 1 THEN 4
                WHEN COALESCE(c.isPromo, 0) = 1 THEN 2
                ELSE 0
            END
            + CASE WHEN s.type IN ('box', 'promo', 'memorabilia', 'funny', 'alchemy', 'token',
                                   'masterpiece', 'minigame', 'vanguard', 'treasure_chest') THEN 1 ELSE 0 END
            AS PrintingRank,
            s.releaseDate AS ReleaseDate
        FROM cards c
        LEFT JOIN cardIdentifiers ci ON c.uuid = ci.uuid
        LEFT JOIN sets s ON c.setCode = s.code
        WHERE c.side = 'a' OR c.side IS NULL
    """
    const val SelectImportLookupRowsTokens = """
        SELECT c.uuid AS UUID, c.name AS Name, c.faceName AS FaceName, c.setCode AS SetCode, s.name AS SetName,
            c.number AS Number, ti.scryfallId AS ScryfallId, NULL AS AsciiName, 8 AS PrintingRank, s.releaseDate AS ReleaseDate
        FROM tokens c
        LEFT JOIN tokenIdentifiers ti ON c.uuid = ti.uuid
        LEFT JOIN sets s ON c.setCode = s.code
    """
    const val SelectImportLookupRows = "$SelectImportLookupRowsCards UNION ALL $SelectImportLookupRowsTokens"

    const val CollectionGetQuantity = "SELECT quantity FROM my_collection WHERE card_uuid = @uuid"
    const val CollectionUpdateQuantity =
        "UPDATE my_collection SET quantity = @qty, is_foil = @isFoil, is_etched = @isEtched WHERE card_uuid = @uuid"
    const val CollectionUpsertAddCard = """
        INSERT INTO my_collection (card_uuid, quantity, is_foil, is_etched, sort_order)
        VALUES (@uuid, @qty, @isFoil, @isEtched, (SELECT COALESCE(MAX(sort_order), 0) + 1 FROM my_collection))
        ON CONFLICT(card_uuid) DO UPDATE SET
            quantity = my_collection.quantity + excluded.quantity,
            is_foil = MAX(my_collection.is_foil, excluded.is_foil),
            is_etched = MAX(my_collection.is_etched, excluded.is_etched)
    """
    const val CollectionDeleteCard = "DELETE FROM my_collection WHERE card_uuid = @uuid"
    const val CollectionDeleteAll = "DELETE FROM my_collection"
    const val CollectionGetFinishFlags =
        "SELECT is_foil AS IsFoil, is_etched AS IsEtched FROM my_collection WHERE card_uuid = @uuid"
    const val CollectionTrySetReferenceBaselineIfMissing = """
        UPDATE my_collection SET reference_price_usd = @price, reference_captured_at = @captured
        WHERE card_uuid = @uuid AND (reference_price_usd IS NULL OR reference_price_usd <= 0)
    """
    const val CollectionSetReferenceBaseline = """
        UPDATE my_collection SET reference_price_usd = @price, reference_captured_at = @captured WHERE card_uuid = @uuid
    """
    const val CollectionGetAll =
        "SELECT card_uuid AS CardUuid, quantity, date_added AS DateAdded, sort_order AS SortOrder, is_foil AS IsFoil, is_etched AS IsEtched, reference_price_usd AS ReferencePriceUsd, reference_captured_at AS ReferenceCapturedAt FROM my_collection ORDER BY sort_order ASC, date_added DESC"
    const val CollectionGetForPricing =
        "SELECT card_uuid AS CardUuid, quantity, is_foil AS IsFoil, is_etched AS IsEtched FROM my_collection"
    const val CollectionGridLoad = """
        SELECT mc.card_uuid AS CardUuid, mc.quantity AS Quantity, mc.date_added AS DateAdded, mc.sort_order AS SortOrder,
            mc.is_foil AS IsFoil, mc.is_etched AS IsEtched, mc.reference_price_usd AS ReferencePriceUsd,
            mc.reference_captured_at AS ReferenceCapturedAt, COALESCE(c.uuid, t.uuid) AS Uuid,
            COALESCE(c.name, t.name) AS Name, COALESCE(c.type, t.type) AS CardType, COALESCE(c.manaCost, t.manaCost) AS ManaCost,
            c.manaValue AS ManaValue, c.faceManaValue AS FaceManaValue, COALESCE(c.colorIdentity, t.colorIdentity) AS ColorIdentity,
            c.rarity AS Rarity, COALESCE(c.setCode, t.setCode) AS SetCode, COALESCE(c.number, t.number) AS Number,
            COALESCE(c.isOnlineOnly, 0) AS IsOnlineOnly, COALESCE(ci.scryfallId, tci.scryfallId) AS ScryfallId
        FROM col.my_collection mc
        LEFT JOIN cards c ON c.uuid = mc.card_uuid
        LEFT JOIN tokens t ON t.uuid = mc.card_uuid AND c.uuid IS NULL
        LEFT JOIN cardIdentifiers ci ON ci.uuid = c.uuid
        LEFT JOIN tokenIdentifiers tci ON tci.uuid = t.uuid
        WHERE COALESCE(c.uuid, t.uuid) IS NOT NULL
        ORDER BY mc.sort_order ASC, mc.date_added DESC
    """
    const val CollectionReorderItem = "UPDATE my_collection SET sort_order = @sortOrder WHERE card_uuid = @uuid"
    const val CollectionCheckExists = "SELECT 1 FROM my_collection WHERE card_uuid = @uuid"
    const val CollectionStatsAggregates = """
        WITH coll AS (
            SELECT mc.quantity, mc.is_foil, mc.is_etched, COALESCE(cc.type, tt.type, '') AS type, cc.rarity AS rarity, cc.manaValue AS manaValue
            FROM col.my_collection mc
            LEFT JOIN cards cc ON cc.uuid = mc.card_uuid
            LEFT JOIN tokens tt ON tt.uuid = mc.card_uuid
        )
        SELECT
            COALESCE(SUM(quantity), 0) AS TotalCards,
            COUNT(*) AS UniqueCards,
            COALESCE(SUM(CASE WHEN type LIKE '%Creature%' THEN quantity ELSE 0 END), 0) AS CreatureCount,
            COALESCE(SUM(CASE WHEN type LIKE '%Land%' THEN quantity ELSE 0 END), 0) AS LandCount,
            COALESCE(SUM(CASE WHEN type NOT LIKE '%Creature%' AND type NOT LIKE '%Land%' THEN quantity ELSE 0 END), 0) AS SpellCount,
            COALESCE(SUM(CASE WHEN rarity IS NULL THEN quantity WHEN rarity = 'common' THEN quantity ELSE 0 END), 0) AS CommonCount,
            COALESCE(SUM(CASE WHEN rarity = 'uncommon' THEN quantity ELSE 0 END), 0) AS UncommonCount,
            COALESCE(SUM(CASE WHEN rarity = 'rare' THEN quantity ELSE 0 END), 0) AS RareCount,
            COALESCE(SUM(CASE WHEN rarity = 'mythic' THEN quantity ELSE 0 END), 0) AS MythicCount,
            COALESCE(SUM(CASE WHEN (is_foil IS NOT NULL AND is_foil != 0) OR (is_etched IS NOT NULL AND is_etched != 0) THEN quantity ELSE 0 END), 0) AS FoilCount,
            COALESCE(SUM(CASE WHEN type NOT LIKE '%Land%' THEN COALESCE(manaValue, 0) * quantity ELSE 0 END), 0.0) AS TotalCMC,
            COALESCE(SUM(CASE WHEN type NOT LIKE '%Land%' THEN quantity ELSE 0 END), 0) AS NonLandCount
        FROM coll
    """

    const val DeckInsert =
        "INSERT INTO Decks (Name, Format, Description, CoverCardId, CommanderId, CommanderName, PartnerId, ColorIdentity, CommanderArchetype) VALUES (@Name, @Format, @Description, @CoverCardId, @CommanderId, @CommanderName, @PartnerId, @ColorIdentity, @CommanderArchetype)"
    const val DeckUpdate =
        "UPDATE Decks SET Name = @Name, Description = @Description, CoverCardId = @CoverCardId, DateModified = CURRENT_TIMESTAMP, CommanderId = @CommanderId, CommanderName = @CommanderName, PartnerId = @PartnerId, ColorIdentity = @ColorIdentity, CommanderArchetype = @CommanderArchetype WHERE Id = @Id"
    const val DeckGetLastId = "SELECT last_insert_rowid() AS Id"
    const val DeckGet = "SELECT * FROM Decks WHERE Id = @Id"
    const val DeckGetAll = """
        SELECT d.*, CAST(IFNULL(t.Total, 0) AS INTEGER) AS CardCount
        FROM Decks d
        LEFT JOIN (SELECT DeckId, SUM(Quantity) AS Total FROM DeckCards GROUP BY DeckId) AS t ON t.DeckId = d.Id
        ORDER BY d.DateModified DESC
    """
    const val DeckDelete = "DELETE FROM Decks WHERE Id = @Id"
    const val DeckDeleteCards = "DELETE FROM DeckCards WHERE DeckId = @Id"
    const val DeckAddCard =
        "INSERT OR REPLACE INTO DeckCards (DeckId, CardId, Quantity, Section, DateAdded) VALUES (@DeckId, @CardId, @Quantity, @Section, @DateAdded)"
    const val DeckRemoveCard = "DELETE FROM DeckCards WHERE DeckId = @DeckId AND CardId = @CardId AND Section = @Section"
    const val DeckUpdateCardQuantity =
        "UPDATE DeckCards SET Quantity = @Quantity WHERE DeckId = @DeckId AND CardId = @CardId AND Section = @Section"
    const val DeckGetCards = "SELECT * FROM DeckCards WHERE DeckId = @DeckId"
    const val DeckGetCardCount = "SELECT COALESCE(SUM(Quantity), 0) FROM DeckCards WHERE DeckId = @DeckId"

    const val FtsExistsCheck = "SELECT 1 FROM sqlite_master WHERE type='table' AND name='av_cards_fts' LIMIT 1"
    const val CondFtsMatchPrefix = "c.uuid IN (SELECT uuid FROM av_cards_fts WHERE av_cards_fts MATCH @"
    const val OrderByFtsRelevanceThenName =
        "ORDER BY (SELECT bm25(av_cards_fts) FROM av_cards_fts WHERE av_cards_fts.uuid = c.uuid LIMIT 1) ASC, c.name"

    const val SqlWhere = " WHERE "
    const val SqlAnd = " AND "
    const val SqlOrderBy = "ORDER BY "
    const val SqlDesc = " DESC"
    const val SqlLimit = "LIMIT "
    const val SqlOffset = " OFFSET "
    const val CountWrapper = "SELECT COUNT(*) as cnt FROM ("
    const val ResultTotalCountColumnName = "av_result_total"

    const val BaseCards = """
        SELECT
        c.artist, c.artistIds, c.asciiName, c.attractionLights, c.availability, c.boosterTypes,
        c.borderColor, c.cardParts, c.colorIdentity, c.colorIndicator, c.colors, c.defense,
        c.duelDeck, c.edhrecRank, c.edhrecSaltiness, c.faceConvertedManaCost,
        c.faceFlavorName, c.faceManaValue, c.faceName, c.facePrintedName, c.finishes,
        c.flavorName, c.flavorText, c.frameEffects, c.frameVersion, c.hand, c.hasAlternativeDeckLimit,
        c.hasContentWarning, c.isAlternative, c.isFullArt, c.isFunny, c.isGameChanger,
        c.isOnlineOnly, c.isOversized, c.isPromo, c.isRebalanced, c.isReprint, c.isReserved,
        c.isStorySpotlight, c.isTextless, c.isTimeshifted, c.keywords, c.language, c.layout,
        c.leadershipSkills, c.life, c.loyalty, c.manaCost, c.manaValue, c.name, c.number,
        c.originalPrintings, c.originalReleaseDate, c.originalText, c.otherFaceIds, c.power,
        c.printedName, c.printedText, c.printedType, c.printings, c.producedMana, c.promoTypes,
        c.rarity, c.rebalancedPrintings, c.relatedCards, c.securityStamp, c.setCode, c.side,
        c.signature, c.sourceProducts, c.subsets, c.subtypes, c.supertypes, c.text, c.toughness, c.type,
        c.types, c.uuid, c.variations, c.watermark,
        ci.scryfallId, s.name as setName,
        cl.alchemy, cl.brawl, cl.commander, cl.duel, cl.future, cl.gladiator,
        cl.historic, cl.legacy, cl.modern, cl.oathbreaker, cl.oldschool,
        cl.pauper, cl.paupercommander, cl.penny, cl.pioneer, cl.predh,
        cl.premodern, cl.standard, cl.standardbrawl, cl.timeless, cl.vintage,
        cp.cardKingdom, cp.cardKingdomFoil, cp.cardKingdomEtched,
        cp.cardmarket, cp.tcgplayer, cp.tcgplayerEtched,
        ci.scryfallOracleId AS scryfallOracleId, s.releaseDate AS setReleaseDate
        FROM cards c
        LEFT JOIN cardIdentifiers ci ON c.uuid = ci.uuid
        LEFT JOIN sets s ON c.setCode = s.code
        LEFT JOIN cardLegalities cl ON c.uuid = cl.uuid
        LEFT JOIN cardPurchaseUrls cp ON c.uuid = cp.uuid
    """

    const val BaseTokens = """
        SELECT c.artist, c.artistIds, c.asciiName, c.attractionLights, c.availability, c.boosterTypes,
        c.borderColor, NULL AS cardParts, c.colorIdentity, c.colorIndicator, c.colors, NULL AS defense,
        NULL AS duelDeck, NULL AS edhrecRank, c.edhrecSaltiness, NULL AS faceConvertedManaCost,
        NULL AS faceFlavorName, NULL AS faceManaValue, c.faceName, NULL AS facePrintedName, c.finishes,
        c.flavorName, c.flavorText, c.frameEffects, c.frameVersion, NULL AS hand, NULL AS hasAlternativeDeckLimit,
        NULL AS hasContentWarning, NULL AS isAlternative, c.isFullArt, c.isFunny, NULL AS isGameChanger,
        NULL AS isOnlineOnly, c.isOversized, c.isPromo, NULL AS isRebalanced, c.isReprint, NULL AS isReserved,
        NULL AS isStorySpotlight, c.isTextless, NULL AS isTimeshifted, c.keywords, c.language, c.layout,
        NULL AS leadershipSkills, NULL AS life, NULL AS loyalty, c.manaCost, NULL AS manaValue, c.name, c.number,
        NULL AS originalPrintings, NULL AS originalReleaseDate, c.originalText, c.otherFaceIds, c.power,
        NULL AS printedName, NULL AS printedText, c.printedType, NULL AS printings, c.producedMana, c.promoTypes,
        NULL AS rarity, NULL AS rebalancedPrintings, c.relatedCards, c.securityStamp, c.setCode, c.side,
        c.signature, c.sourceProducts, NULL AS subsets, c.subtypes, c.supertypes, c.text, c.toughness, c.type,
        c.types, c.uuid, NULL AS variations, c.watermark,
        ci.scryfallId, s.name as setName,
        NULL as alchemy, NULL as brawl, NULL as commander, NULL as duel, NULL as future, NULL as gladiator,
        NULL as historic, NULL as legacy, NULL as modern, NULL as oathbreaker, NULL as oldschool,
        NULL as pauper, NULL as paupercommander, NULL as penny, NULL as pioneer, NULL as predh,
        NULL as premodern, NULL as standard, NULL as standardbrawl, NULL as timeless, NULL as vintage,
        NULL as cardKingdom, NULL as cardKingdomFoil, NULL as cardKingdomEtched,
        NULL as cardmarket, NULL as tcgplayer, NULL as tcgplayerEtched,
        ci.scryfallOracleId AS scryfallOracleId, s.releaseDate AS setReleaseDate
        FROM tokens c
        LEFT JOIN tokenIdentifiers ci ON c.uuid = ci.uuid
        LEFT JOIN sets s ON c.setCode = s.code
    """

    const val BaseCardsAndTokens = "SELECT * FROM ($BaseCards UNION ALL $BaseTokens) c"

    val BaseCollection: String = """
        SELECT * FROM (
        ${patchCollection(BaseCards, true)}
        UNION ALL
        ${patchCollection(BaseTokens, false)}
        ) c
    """

    const val BaseSets = "SELECT * FROM sets"
    const val SelectSetsForFilter = "SELECT code AS Code, name AS Name FROM sets ORDER BY name"
    const val SelectSetsBrowse = """
        SELECT s.code AS Code, s.name AS Name, s.releaseDate AS ReleaseDate, s.parentCode AS ParentCode,
            p.name AS ParentSetName, CASE WHEN COALESCE(s.isPartialPreview, 0) = 1 THEN 1 ELSE 0 END AS IsPartialPreview,
            ((SELECT COUNT(*) FROM cards c WHERE c.setCode = s.code AND (c.side = 'a' OR c.side IS NULL))
            + (SELECT COUNT(*) FROM tokens t WHERE t.setCode = s.code AND (t.side = 'a' OR t.side IS NULL))) AS CardCount
        FROM sets s LEFT JOIN sets p ON p.code = s.parentCode
        ORDER BY s.releaseDate DESC NULLS LAST, s.name COLLATE NOCASE
    """

    const val CondName = "c.name LIKE @"
    const val CondText = "c.text LIKE @"
    const val CondType = "c.type LIKE @"
    const val CondUuid = "c.uuid = @"
    const val CondColors = "c.colors LIKE @"
    const val CondColorless = "(c.colors IS NULL OR c.colors = '' OR TRIM(c.colors) = '' OR c.colors = '[]')"
    const val CondColorIdentityColorless =
        "(c.colorIdentity IS NULL OR c.colorIdentity = '' OR TRIM(c.colorIdentity) = '' OR c.colorIdentity = '[]')"
    const val CondManaValue = "c.manaValue = @"
    const val CondManaValueBetween = "c.manaValue BETWEEN @"
    const val CondPower = "c.power = @"
    const val CondToughness = "c.toughness = @"
    const val CondArtist = "c.artist LIKE @"
    const val CondInCollection = "EXISTS (SELECT 1 FROM col.my_collection WHERE card_uuid = c.uuid)"
    const val CondSidePrimary = "(c.side = 'a' OR c.side IS NULL)"
    const val CondNoVariations = "(c.variations IS NULL OR c.variations = '' OR c.variations = '[]')"
    const val CondCommanderOnly = """
        (
            (c.leadershipSkills IS NOT NULL AND TRIM(c.leadershipSkills) != '' AND json_extract(c.leadershipSkills, '$.commander') = 1)
            OR ((c.type LIKE '%Legendary%' AND c.type LIKE '%Creature%') OR (c.text LIKE '%can be your commander%'))
        )
    """
    const val CondGameChangerOnly = "(c.isGameChanger = 1)"

    const val SelectOtherPrintingsByOracleIdCatalog = """
        SELECT c.uuid AS Uuid, ci.scryfallId AS ScryfallId, c.setCode AS SetCode, s.name AS SetName, c.number AS Number,
            c.rarity AS Rarity, s.releaseDate AS SetReleaseDate, 0 AS CollectionQuantity, 0 AS IsFoilOwned, 0 AS IsEtchedOwned
        FROM cards c
        INNER JOIN cardIdentifiers ci ON c.uuid = ci.uuid
        LEFT JOIN sets s ON c.setCode = s.code
        WHERE ci.scryfallOracleId = @OracleId AND (c.side = 'a' OR c.side IS NULL OR TRIM(c.side) = '')
        ORDER BY s.releaseDate DESC NULLS LAST, c.setCode COLLATE NOCASE, c.number
        LIMIT 200
    """
    const val SelectOtherPrintingsByOracleId = """
        SELECT c.uuid AS Uuid, ci.scryfallId AS ScryfallId, c.setCode AS SetCode, s.name AS SetName, c.number AS Number,
            c.rarity AS Rarity, s.releaseDate AS SetReleaseDate, COALESCE(mc.quantity, 0) AS CollectionQuantity,
            COALESCE(mc.is_foil, 0) AS IsFoilOwned, COALESCE(mc.is_etched, 0) AS IsEtchedOwned
        FROM cards c
        INNER JOIN cardIdentifiers ci ON c.uuid = ci.uuid
        LEFT JOIN sets s ON c.setCode = s.code
        LEFT JOIN col.my_collection mc ON mc.card_uuid = c.uuid
        WHERE ci.scryfallOracleId = @OracleId AND (c.side = 'a' OR c.side IS NULL OR TRIM(c.side) = '')
        ORDER BY CASE WHEN COALESCE(mc.quantity, 0) > 0 THEN 0 ELSE 1 END, s.releaseDate DESC NULLS LAST, c.setCode COLLATE NOCASE, c.number
        LIMIT 200
    """

    private fun patchCollection(baseSql: String, isCards: Boolean): String {
        return if (isCards) {
            baseSql.replace(
                "cp.tcgplayerEtched,\n        ci.scryfallOracleId AS scryfallOracleId, s.releaseDate AS setReleaseDate\n        FROM cards c\n        LEFT JOIN cardIdentifiers ci ON c.uuid = ci.uuid",
                "cp.tcgplayerEtched,\n        ci.scryfallOracleId AS scryfallOracleId, s.releaseDate AS setReleaseDate,\n        mc.quantity\n        FROM cards c\n        INNER JOIN col.my_collection mc ON c.uuid = mc.card_uuid\n        LEFT JOIN cardIdentifiers ci ON c.uuid = ci.uuid"
            )
        } else {
            baseSql.replace(
                "NULL as tcgplayerEtched,\n        ci.scryfallOracleId AS scryfallOracleId, s.releaseDate AS setReleaseDate\n        FROM tokens c\n        LEFT JOIN tokenIdentifiers ci ON c.uuid = ci.uuid",
                "NULL as tcgplayerEtched,\n        ci.scryfallOracleId AS scryfallOracleId, s.releaseDate AS setReleaseDate,\n        mc.quantity\n        FROM tokens c\n        INNER JOIN col.my_collection mc ON c.uuid = mc.card_uuid\n        LEFT JOIN tokenIdentifiers ci ON c.uuid = ci.uuid"
            )
        }
    }
}
