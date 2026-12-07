#!/usr/bin/env bash
# Inventory MediatR usage before removing it. Read-only.
# Usage: bash mediatr-inventory.sh [repo-root]
set -uo pipefail
ROOT="${1:-.}"
cd "$ROOT" || exit 1

src() { grep -rnE "$1" --include='*.cs' . 2>/dev/null | grep -vE '/(bin|obj)/'; }
count() { src "$1" | wc -l | tr -d ' '; }

echo "== Package references (csproj, props, Directory.Packages.props)"
grep -rnE 'Include="MediatR[^"]*"' --include='*.csproj' --include='*.props' --include='*.targets' . | grep -vE '/(bin|obj)/'

echo
echo "== Counts"
printf '%-34s %s\n' "IRequest<T> / IRequest" "$(count ':\s*IRequest(<|\b)|,\s*IRequest(<|\b)')"
printf '%-34s %s\n' "IRequestHandler" "$(count 'IRequestHandler<')"
printf '%-34s %s\n' "INotification (events)" "$(count '\bINotification\b')"
printf '%-34s %s\n' "INotificationHandler" "$(count 'INotificationHandler<')"
printf '%-34s %s\n' "IPipelineBehavior" "$(count 'IPipelineBehavior<')"
printf '%-34s %s\n' "Pre/PostProcessor, ExceptionHandler" "$(count 'IRequest(Pre|Post)Processor<|IRequestException(Handler|Action)<')"
printf '%-34s %s\n' "IStreamRequest(Handler)" "$(count 'IStreamRequest(Handler)?<')"
printf '%-34s %s\n' "IMediator / ISender / IPublisher" "$(count '\b(IMediator|ISender|IPublisher)\b')"
printf '%-34s %s\n' ".Send( calls" "$(count '\.Send\(')"
printf '%-34s %s\n' ".Publish( calls" "$(count '\.Publish\(')"
printf '%-34s %s\n' "Unit return type" "$(count '\bUnit\b')"

echo
echo "== Registration (AddMediatR, behaviors, notification publisher)"
src 'AddMediatR|AddOpenBehavior|AddBehavior|NotificationPublisher|LicenseKey'

echo
echo "== Pipeline behaviors (replace each one before removing the package)"
src 'IPipelineBehavior<' | cut -d: -f1 | sort -u

echo
echo "== Notifications and their handlers"
src ':\s*INotification\b|INotificationHandler<'

echo
echo "== Every Send/Publish call site: mark each as endpoint, handler, job, consumer or test"
src '\.(Send|Publish|CreateStream)\('


echo
echo "== Files that reference MediatR types"
src '^using MediatR' | cut -d: -f1 | sort -u
