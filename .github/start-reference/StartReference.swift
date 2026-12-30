import SwiftUI

// A plain SwiftUI app with a first page like the Counter sample's. measure-watch-app.py starts both in turns, as CI's machines differ
// too much in how fast they start any app. A change here changes what the sample's start is compared with.
@main
struct StartReference: App {
    var body: some Scene {
        WindowGroup {
            NavigationStack {
                ScrollView {
                    VStack(spacing: 8) {
                        Text("Watchious").font(.title3)
                        ForEach(1..<46) { number in
                            Button("Page \(number)") {}
                        }
                    }
                }
            }
            .onAppear {
                AppStart.firstScreenIsReady()
            }
        }
    }
}
