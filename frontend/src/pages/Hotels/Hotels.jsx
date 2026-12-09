import { useEffect, useState } from "react";
import { useSearchParams } from "react-router-dom";
import HotelFilters from "../../components/hotel/subcomponents/Hotels/HotelFilters";
import Card from "../../components/hotel/subcomponents/Hotels/Card";
import ListingLayout from "../../components/ui/ListingLayout";
import useDebounce from "../../hooks/useDebounce";
import usePageFor from "../../hooks/usePageFor";
import { fetchHotels } from "../../services/hotels";
import { serviceInfo } from "../../constants/hotelServices";
import { countryName } from "../../i18n/names";
import { useTranslation } from "react-i18next";


const SORT_OPTIONS = [
  { value: "id", label: "hotels.sort.newest" },
  { value: "name", label: "hotels.sort.name" },
  { value: "rating", label: "hotels.sort.class" },
  { value: "score", label: "hotels.sort.score" },
];

const EMPTY_FILTERS = { countries: [], ratings: [], services: [] };

function Hotels() {
  const { t } = useTranslation();
  // ?search= and ?country= come from the search box on the home page.
  const [searchParams] = useSearchParams();
  const [search, setSearch] = useState(searchParams.get("search") ?? "");
  const [sortItem, setSortItem] = useState("id");
  const [sortOrder, setSortOrder] = useState("desc");
  const [itemsCount, setItemsCount] = useState(12);
  const [filterBy, setFilterBy] = useState(() => {
    const country = searchParams.get("country");
    return country ? { ...EMPTY_FILTERS, countries: [country] } : EMPTY_FILTERS;
  });

  const [result, setResult] = useState({ hotels: [], totalCount: 0, totalPages: 0 });
  // Kept between requests, so the country list does not blink while a page loads.
  const [countries, setCountries] = useState([]);
  const [loading, setLoading] = useState(true);
  const [loadError, setLoadError] = useState(false);
  const [reloadKey, setReloadKey] = useState(0);
  const debouncedSearch = useDebounce(search);

  const [page, changePage] = usePageFor(JSON.stringify([debouncedSearch, sortItem, sortOrder, itemsCount, filterBy]));

  useEffect(() => {
    let cancelled = false;
    setLoading(true);
    setLoadError(false);

    // fetchHotels returns undefined when the request failed (it logs the error itself).
    fetchHotels({ search: debouncedSearch, sortItem, sortOrder, itemsCount, page, ...filterBy })
      .then((response) => {
        if (cancelled) return;
        setLoadError(response === undefined);
        if (!response) return;
        setResult({ hotels: response.hotels ?? [], totalCount: response.totalCount, totalPages: response.totalPages });
        setCountries(response.countries ?? []);
      })
      .catch(() => !cancelled && setLoadError(true))
      .finally(() => !cancelled && setLoading(false));

    // Ignore responses of outdated requests (fast typing / filter clicks).
    return () => {
      cancelled = true;
    };
  }, [debouncedSearch, sortItem, sortOrder, itemsCount, filterBy, page, reloadKey]);

  const removeFrom = (key, value) => () => setFilterBy((f) => ({ ...f, [key]: f[key].filter((x) => x !== value) }));

  const activeFilters = [
    ...filterBy.countries.map((c) => ({ key: `country-${c}`, label: countryName(c), onRemove: removeFrom("countries", c) })),
    ...filterBy.ratings.map((r) => ({ key: `rating-${r}`, label: `${r} ★`, onRemove: removeFrom("ratings", r) })),
    ...filterBy.services.map((s) => ({ key: `service-${s}`, label: serviceInfo(s).label, onRemove: removeFrom("services", s) })),
  ];

  const resetFilters = () => {
    setSearch("");
    setFilterBy(EMPTY_FILTERS);
  };

  return (
    <ListingLayout
      title={t("nav.hotels")}
      subtitle={t("hotels.subtitle")}
      filters={<HotelFilters filter={filterBy} setFilter={setFilterBy} countries={countries} />}
      search={search}
      onSearchChange={setSearch}
      searchPlaceholder={t("hotels.searchPlaceholder")}
      sortOptions={SORT_OPTIONS.map((o) => ({ ...o, label: t(o.label) }))}
      sortItem={sortItem}
      onSortItemChange={setSortItem}
      sortOrder={sortOrder}
      onSortOrderChange={setSortOrder}
      pageSize={itemsCount}
      onPageSizeChange={setItemsCount}
      activeFilters={activeFilters}
      onResetFilters={resetFilters}
      loading={loading}
      loadError={loadError}
      onRetry={() => setReloadKey((k) => k + 1)}
      itemCount={result.hotels.length}
      page={page}
      totalPages={result.totalPages}
      totalCount={result.totalCount}
      onPageChange={changePage}
      emptyTitle={t("hotels.empty")}
    >
      {result.hotels.map((hotel) => (
        <Card
          key={hotel.id}
          id={hotel.id}
          name={hotel.name}
          preview={hotel.preview}
          rating={hotel.rating}
          address={hotel.address}
          userScore={hotel.userScore}
          services={hotel.services}
        />
      ))}
    </ListingLayout>
  );
}

export default Hotels;
