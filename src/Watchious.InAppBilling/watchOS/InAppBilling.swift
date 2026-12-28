import Foundation
import StoreKit

// StoreKit 2 for Watchious.InAppBilling (watchOS/AppleStore.cs).

// The token of the question, and a WatchiousStoreAnswer as JSON. The token 0 says that the user's purchases changed, without an answer.
public typealias WatchiousStoreCallback = @convention(c) (Int64, UnsafePointer<CChar>) -> Void

// AppleStoreAnswer in C#.
struct WatchiousStoreAnswer: Encodable {
    var products: [WatchiousProduct]?
    var purchases: [WatchiousPurchase]?
    // The name of a PurchaseStatus.
    var status: String?
    // The name of an InAppBillingError.
    var error: String?
    var message: String?
}

struct WatchiousProduct: Encodable {
    struct Period: Encodable {
        let count: Int
        // The name of a BillingPeriodUnit.
        let unit: String

        init(_ period: Product.SubscriptionPeriod) {
            count = period.value
            switch period.unit {
            case .day:
                unit = "Day"
            case .week:
                unit = "Week"
            case .month:
                unit = "Month"
            case .year:
                unit = "Year"
            @unknown default:
                unit = "Day"
            }
        }
    }

    struct Offer: Encodable {
        let price: String
        let formattedPrice: String
        let period: Period
        let count: Int

        init(_ offer: Product.SubscriptionOffer) {
            price = "\(offer.price)"
            formattedPrice = offer.displayPrice
            period = Period(offer.period)
            count = offer.periodCount
        }
    }

    let id: String
    let name: String
    let description: String
    // As text, so that JSON doesn't round it.
    let price: String
    let currencyCode: String
    let formattedPrice: String
    let period: Period?
    let introductoryOffer: Offer?

    init(_ product: Product) async {
        id = product.id
        name = product.displayName
        description = product.description
        price = "\(product.price)"
        currencyCode = product.priceFormatStyle.currencyCode
        formattedPrice = product.displayPrice
        period = product.subscription.map { Period($0.subscriptionPeriod) }
        guard let subscription = product.subscription, let offer = subscription.introductoryOffer else {
            introductoryOffer = nil
            return
        }
        introductoryOffer = await subscription.isEligibleForIntroOffer ? Offer(offer) : nil
    }
}

struct WatchiousPurchase: Encodable {
    let productId: String
    let transaction: String
    let token: String
    // Seconds since 1970.
    let purchasedAt: Double
    let expiresAt: Double?
    let willRenew: Bool?
    let quantity: Int
    let account: UUID?

    init(_ transaction: Transaction, token: String) async {
        productId = transaction.productID
        self.transaction = String(transaction.id)
        self.token = token
        purchasedAt = transaction.purchaseDate.timeIntervalSince1970
        expiresAt = transaction.expirationDate?.timeIntervalSince1970
        quantity = transaction.purchasedQuantity
        account = transaction.appAccountToken
        if case .verified(let renewal) = await transaction.subscriptionStatus?.renewalInfo {
            willRenew = renewal.willAutoRenew
        } else {
            willRenew = nil
        }
    }
}

final class WatchiousAppStore: @unchecked Sendable {
    static let shared = WatchiousAppStore()

    private let lock = NSLock()
    private var callback: WatchiousStoreCallback?
    private var isListening = false

    // Listens from then on, as StoreKit asks apps to do for as long as they run.
    func start(_ callback: @escaping WatchiousStoreCallback) {
        lock.lock()
        defer { lock.unlock() }
        self.callback = callback
        guard !isListening else {
            return
        }
        isListening = true
        Task.detached {
            for await result in Transaction.updates {
                if case .verified(let transaction) = result {
                    await self.finish(transaction)
                }
                self.send("", token: 0)
            }
        }
        Task.detached {
            for await _ in Product.SubscriptionInfo.Status.updates {
                self.send("", token: 0)
            }
        }
    }

    func answer(_ token: Int64, _ ask: @escaping @Sendable () async throws -> WatchiousStoreAnswer) {
        Task.detached {
            let answer: WatchiousStoreAnswer
            do {
                answer = try await ask()
            } catch {
                answer = Self.describe(error)
            }
            let json = try? JSONEncoder().encode(answer)
            self.send(json.map { String(decoding: $0, as: UTF8.self) } ?? "{}", token: token)
        }
    }

    func products(_ ids: [String]) async throws -> WatchiousStoreAnswer {
        var products: [WatchiousProduct] = []
        for product in try await Product.products(for: ids) {
            products.append(await WatchiousProduct(product))
        }
        return WatchiousStoreAnswer(products: products)
    }

    func buy(_ id: String, account: UUID?) async throws -> WatchiousStoreAnswer {
        guard let product = try await Product.products(for: [id]).first else {
            throw Product.PurchaseError.productUnavailable
        }
        let options: Set<Product.PurchaseOption> = account.map { [.appAccountToken($0)] } ?? []
        switch try await product.purchase(options: options) {
        case .success(let result):
            let transaction = try result.payloadValue
            await finish(transaction)
            return WatchiousStoreAnswer(purchases: [await WatchiousPurchase(transaction, token: result.jwsRepresentation)], status: "Purchased")
        case .pending:
            return WatchiousStoreAnswer(status: "Pending")
        case .userCancelled:
            return WatchiousStoreAnswer(status: "Cancelled")
        @unknown default:
            return WatchiousStoreAnswer(status: "Pending")
        }
    }

    // Without those that Apple didn't sign.
    func purchases() async -> WatchiousStoreAnswer {
        var purchases: [WatchiousPurchase] = []
        for await result in Transaction.currentEntitlements {
            if case .verified(let transaction) = result, !transaction.isUpgraded {
                await finish(transaction)
                purchases.append(await WatchiousPurchase(transaction, token: result.jwsRepresentation))
            }
        }
        // A consumable is nobody's any more once its transaction is finished.
        for await result in Transaction.unfinished {
            if case .verified(let transaction) = result, transaction.productType == .consumable, transaction.revocationDate == nil {
                purchases.append(await WatchiousPurchase(transaction, token: result.jwsRepresentation))
            }
        }
        return WatchiousStoreAnswer(purchases: purchases)
    }

    func restore() async throws -> WatchiousStoreAnswer {
        do {
            try await AppStore.sync()
        } catch StoreKitError.userCancelled {
        }
        return await purchases()
    }

    func consume(_ id: String) async -> WatchiousStoreAnswer {
        for await result in Transaction.unfinished where String(result.unsafePayloadValue.id) == id {
            await result.unsafePayloadValue.finish()
            return WatchiousStoreAnswer()
        }
        return WatchiousStoreAnswer(error: "NotOwned", message: "StoreKit has no unfinished transaction \(id). Is the product a consumable?")
    }

    // Everything but a consumable stays the user's afterwards. StoreKit tells of an unfinished one at each start again.
    private func finish(_ transaction: Transaction) async {
        if transaction.productType != .consumable || transaction.revocationDate != nil {
            await transaction.finish()
        }
    }

    private func send(_ json: String, token: Int64) {
        lock.lock()
        let callback = callback
        lock.unlock()
        json.withCString { callback?(token, $0) }
    }

    private static func describe(_ error: any Error) -> WatchiousStoreAnswer {
        let name: String
        switch error {
        case StoreKitError.networkError:
            name = "NoNetwork"
        case StoreKitError.notAvailableInStorefront, Product.PurchaseError.productUnavailable:
            name = "ProductNotAvailable"
        case Product.PurchaseError.purchaseNotAllowed:
            name = "PaymentsNotAllowed"
        case StoreKitError.systemError:
            name = "StoreUnavailable"
        case is VerificationResult<Transaction>.VerificationError:
            name = "NotVerified"
        default:
            name = "Unknown"
        }
        return WatchiousStoreAnswer(error: name, message: String(reflecting: error))
    }
}

@_cdecl("watchious_store_start")
public func watchiousStoreStart(_ callback: @escaping WatchiousStoreCallback) {
    WatchiousAppStore.shared.start(callback)
}

@_cdecl("watchious_store_can_make_payments")
public func watchiousStoreCanMakePayments() -> Int32 {
    AppStore.canMakePayments ? 1 : 0
}

// The ids as a JSON array.
@_cdecl("watchious_store_products")
public func watchiousStoreProducts(_ ids: UnsafePointer<CChar>, _ token: Int64) {
    let ids = Data(String(cString: ids).utf8)
    WatchiousAppStore.shared.answer(token) {
        try await WatchiousAppStore.shared.products(JSONDecoder().decode([String].self, from: ids))
    }
}

// The account is a UUID, or empty.
@_cdecl("watchious_store_buy")
public func watchiousStoreBuy(_ id: UnsafePointer<CChar>, _ account: UnsafePointer<CChar>, _ token: Int64) {
    let id = String(cString: id)
    let account = UUID(uuidString: String(cString: account))
    WatchiousAppStore.shared.answer(token) {
        try await WatchiousAppStore.shared.buy(id, account: account)
    }
}

@_cdecl("watchious_store_purchases")
public func watchiousStorePurchases(_ token: Int64) {
    WatchiousAppStore.shared.answer(token) {
        await WatchiousAppStore.shared.purchases()
    }
}

@_cdecl("watchious_store_restore")
public func watchiousStoreRestore(_ token: Int64) {
    WatchiousAppStore.shared.answer(token) {
        try await WatchiousAppStore.shared.restore()
    }
}

@_cdecl("watchious_store_consume")
public func watchiousStoreConsume(_ transaction: UnsafePointer<CChar>, _ token: Int64) {
    let id = String(cString: transaction)
    WatchiousAppStore.shared.answer(token) {
        await WatchiousAppStore.shared.consume(id)
    }
}
