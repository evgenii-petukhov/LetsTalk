import {
    EnvironmentProviders,
    inject,
    makeEnvironmentProviders,
    provideAppInitializer,
} from '@angular/core';
import { ApiService } from '../services/api.service';
import { GraphqlApiService } from '../services/graphql-api.service';
import { GraphqlNotificationsService } from '../services/graphql-notifications.service';
import { NotificationsTransport } from '../services/notifications-transport';
import { SignalrService } from '../services/signalr.service';

type ApiMode = 'rest' | 'graphql';

// The mode is fixed when the app is built or deployed and must match the back end (spec 007, FR-011).
// Anything else, such as a placeholder the deployment did not replace, stops the app instead of picking a mode.
function readApiMode(value: string): ApiMode {
    if (value !== 'rest' && value !== 'graphql') {
        throw new Error(
            `Unknown apiMode '${value}': it must be 'rest' or 'graphql'`,
        );
    }

    return value;
}

export function provideApiMode(value: string): EnvironmentProviders {
    return makeEnvironmentProviders([
        provideAppInitializer(() => {
            readApiMode(value);
        }),
        {
            provide: ApiService,
            useFactory: () =>
                readApiMode(value) === 'graphql'
                    ? new GraphqlApiService()
                    : new ApiService(),
        },
        {
            provide: NotificationsTransport,
            // injected, not created, so only the service of this mode ever exists
            useFactory: () =>
                readApiMode(value) === 'graphql'
                    ? inject(GraphqlNotificationsService)
                    : inject(SignalrService),
        },
    ]);
}
