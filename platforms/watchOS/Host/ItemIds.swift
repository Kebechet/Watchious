// Of the items of a Virtualize, in their order: "1001-1020,1-1000" (ItemIds.cs).
enum ItemIds {
    static func parse(_ ranges: String?) -> [Int] {
        (ranges ?? "").split(separator: ",").flatMap { range -> [Int] in
            let ends = range.split(separator: "-").compactMap { Int($0) }
            guard let first = ends.first, let last = ends.last, first <= last else {
                return []
            }
            return Array(first...last)
        }
    }
}
