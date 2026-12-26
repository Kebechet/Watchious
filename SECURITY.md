# Security

## Supported versions

While Watchious is at `0.x`, only the newest version of the `Kebechet.Watchious.*` packages gets fixes. A fix is a new version,
and [the changelog](CHANGELOG.md) names it. Earlier versions stay on nuget.org as they are. For one with
a known vulnerability NuGet [warns](https://learn.microsoft.com/nuget/concepts/auditing-packages) when an app restores it.

## Reporting a vulnerability

⚠️ Please don't open an issue: everybody can read it. Use
[Report a vulnerability](https://github.com/Kebechet/Watchious/security/advisories/new) on GitHub instead, which only the maintainer
sees. Say:

- which package and version, and whether it is about an Apple Watch, Wear OS or the computer that the app is built on;
- what somebody can do with it, and how to see it, with a small app if possible;
- whether it is known elsewhere already.

You get an answer within a week. When it is confirmed, the fix comes out as a new version together with an advisory that credits
you, unless you prefer not to be named.

## What belongs here

- The code that an app gets from the packages: the hosts, the services, what they store and send.
- What runs on the developer's computer: the build targets and their tools, the preview, the inspector and live mode, which open
  ports ([what they protect](README.md#the-token)).
- The workflows that build and publish the packages.

A vulnerability of .NET, AndroidX, Play services or another library goes to its own project. Tell us too when Watchious brings a
version with a known one. Dependabot and CodeQL look at this repository every week and at each pull request.
